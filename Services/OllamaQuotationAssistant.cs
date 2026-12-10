using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using CotizadorIA.Models;
using Microsoft.Extensions.Options;

namespace CotizadorIA.Services;

public sealed class OllamaQuotationAssistant : IQuotationAssistant, IQuotationChatAssistant
{
    private readonly HttpClient _httpClient;
    private readonly OllamaOptions _options;
    private readonly RuleBasedQuotationAssistant _fallback = new();
    private readonly ILogger<OllamaQuotationAssistant> _logger;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public OllamaQuotationAssistant(
        HttpClient httpClient,
        IOptions<OllamaOptions> options,
        ILogger<OllamaQuotationAssistant> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _logger = logger;

        if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            _httpClient.BaseAddress = new Uri(
                _options.BaseUrl.TrimEnd('/') + "/");
        }
        _httpClient.Timeout = TimeSpan.FromSeconds(
            _options.TimeoutSeconds is > 0
                ? _options.TimeoutSeconds
                : 180);
    }

    public async Task<QuotationAnalysisResult> AnalyzeAsync(
        QuotationAnalysisRequest request,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            return await _fallback.AnalyzeAsync(request, cancellationToken);
        }

        var prompt = BuildAnalysisPrompt(request);
        try
        {
            using var response = await _httpClient.PostAsJsonAsync(
                "api/generate",
                new
                {
                    model = _options.Model,
                    prompt,
                    stream = false,
                    format = "json",
                    options = new
                    {
                        temperature = 0.2
                    }
                },
                cancellationToken);

            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "Ollama devolvió HTTP {StatusCode} durante el análisis.",
                    (int)response.StatusCode);
                return await _fallback.AnalyzeAsync(request, cancellationToken);
            }

            var payload = await response.Content.ReadFromJsonAsync<OllamaGenerateResponse>(
                JsonOptions,
                cancellationToken);
            if (string.IsNullOrWhiteSpace(payload?.Response))
            {
                return await _fallback.AnalyzeAsync(request, cancellationToken);
            }

            var modelResult = JsonSerializer.Deserialize<QuotationAnalysisResult>(
                payload.Response,
                JsonOptions);
            if (modelResult is null
                || string.IsNullOrWhiteSpace(modelResult.ResumenComercial))
            {
                return await _fallback.AnalyzeAsync(request, cancellationToken);
            }

            modelResult.Recomendaciones = modelResult.Recomendaciones
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(10)
                .ToArray();
            if (modelResult.Recomendaciones.Count == 0)
            {
                modelResult.Recomendaciones =
                [
                    "Verifica una última vez cantidades, cliente y observaciones comerciales."
                ];
            }
            return modelResult;
        }
        catch (Exception ex) when (ex is HttpRequestException
            or TaskCanceledException
            or JsonException)
        {
            _logger.LogWarning(
                ex,
                "Ollama no estuvo disponible; se utilizó el análisis local de respaldo.");
            return await _fallback.AnalyzeAsync(request, cancellationToken);
        }
    }

    public async Task<string> ChatAsync(
        QuotationChatRequest request,
        QuotationAnalysisRequest context,
        CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            throw new InvalidOperationException(
                "La integración local con Ollama está deshabilitada.");
        }

        var systemPrompt = """
            Eres un asistente comercial para CotizadorIA.
            Responde únicamente sobre esta cotización y en español.
            Nunca cambies, apruebes o rechaces la cotización, ni inventes datos o precios.
            Puedes mencionar los precios unitarios proporcionados en el contexto.
            Para identificar el producto más caro, compara el precio neto por unidad, no el importe total.
            Si falta información, indícalo claramente.
            Usa una respuesta breve, útil y profesional.
            """;

        using var response = await _httpClient.PostAsJsonAsync(
            "api/chat",
            new
            {
                model = _options.Model,
                stream = false,
                messages = new[]
                {
                    new { role = "system", content = systemPrompt },
                    new
                    {
                        role = "user",
                        content = BuildChatPrompt(context, request.Message)
                    }
                },
                options = new
                {
                    temperature = 0.2
                }
            },
            cancellationToken);

        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Ollama no respondió correctamente (HTTP {(int)response.StatusCode}).");
        }

        var payload = await response.Content.ReadFromJsonAsync<OllamaChatResponse>(
            JsonOptions,
            cancellationToken);
        var answer = payload?.Message?.Content?.Trim();
        if (string.IsNullOrWhiteSpace(answer))
        {
            throw new InvalidOperationException(
                "Ollama devolvió una respuesta vacía.");
        }
        return answer;
    }

    private static string BuildAnalysisPrompt(QuotationAnalysisRequest request)
    {
        var lineas = request.Lineas
            .Select((linea, index) =>
                $"{index + 1}. {(string.IsNullOrWhiteSpace(linea.Codigo) ? "Sin SKU" : linea.Codigo)} | " +
                $"{linea.Descripcion} | Cantidad: {linea.Cantidad} | Unidad: {linea.Unidad}")
            .ToList();

        var datos = $"""
            Cliente: {request.Cliente ?? "No definido"}
            Zona: {request.Zona ?? "No definida"}
            Cultivo: {request.Cultivo ?? "No definido"}
            Moneda: {request.Moneda}
            Observaciones: {request.Observaciones ?? "Sin observaciones"}
            Productos:
            {(lineas.Count > 0 ? string.Join(Environment.NewLine, lineas) : "Ninguno")}
            """;

        return $$"""
            Analiza esta cotización para asistir al usuario comercial.
            No inventes datos ni incluyas precios.
            Responde JSON con exactamente estas propiedades:
            {"ResumenComercial":"texto","Recomendaciones":["observación"]}

            Genera un resumen profesional en español y recomendaciones concretas.
            Detecta observaciones vacías, duplicados, cantidades altas, datos incompletos y compatibilidad por verificar.

            DATOS:
            {{datos}}
            """;
    }

    private static string BuildChatPrompt(
        QuotationAnalysisRequest context,
        string message)
    {
        var lineas = context.Lineas
            .Select(linea =>
                $"{linea.Codigo} - {linea.Descripcion}: {linea.Cantidad} {linea.Unidad} | " +
                $"Precio neto por unidad: {(linea.PrecioNetoUnitario.HasValue
                    ? linea.PrecioNetoUnitario.Value.ToString(CultureInfo.InvariantCulture) + " " + context.Moneda
                    : "No disponible")}")
            .ToList();

        var precioMaximo = context.Lineas.Count > 0
            && context.Lineas.All(linea => linea.PrecioNetoUnitario.HasValue)
                ? context.Lineas.Max(linea => linea.PrecioNetoUnitario)
                : null;
        var productosMasCaros = precioMaximo.HasValue
            ? string.Join("; ", context.Lineas
                .Where(linea => linea.PrecioNetoUnitario == precioMaximo)
                .Select(linea => $"{linea.Codigo} - {linea.Descripcion}"))
            : "No se puede determinar con los precios disponibles";

        return $"""
            CONTEXTO DE LA COTIZACIÓN:
            Cliente: {context.Cliente ?? "No definido"}
            Zona: {context.Zona ?? "No definida"}
            Cultivo: {context.Cultivo ?? "No definido"}
            Moneda: {context.Moneda}
            Observaciones: {context.Observaciones ?? "Sin observaciones"}
            Productos: {(lineas.Count > 0 ? string.Join("; ", lineas) : "Ninguno")}
            Producto(s) con mayor precio neto por unidad: {productosMasCaros}

            PREGUNTA DEL USUARIO:
            {message.Trim()}
            """;
    }

    private sealed class OllamaGenerateResponse
    {
        public string? Response { get; set; }
    }

    private sealed class OllamaChatResponse
    {
        public OllamaChatMessage? Message { get; set; }
    }

    private sealed class OllamaChatMessage
    {
        public string? Content { get; set; }
    }
}
