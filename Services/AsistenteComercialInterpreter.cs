using System.Net.Http.Json;
using System.Text.Json;
using CotizadorIA.Models;
using Microsoft.Extensions.Options;

namespace CotizadorIA.Services;

public sealed class AsistenteComercialInterpreter
{
    private readonly HttpClient _client;
    private readonly OllamaOptions _options;

    public AsistenteComercialInterpreter(HttpClient client, IOptions<OllamaOptions> options)
    {
        _client = client;
        _options = options.Value;
        if (!string.IsNullOrWhiteSpace(_options.BaseUrl))
        {
            _client.BaseAddress = new Uri(_options.BaseUrl.TrimEnd('/') + "/");
        }
        _client.Timeout = TimeSpan.FromSeconds(_options.TimeoutSeconds > 0 ? _options.TimeoutSeconds : 60);
    }

    public async Task<AsistenteIntencion> InterpretarAsync(string mensaje, CancellationToken cancellationToken)
    {
        if (!_options.Enabled)
        {
            throw new InvalidOperationException("Ollama está deshabilitado.");
        }

        using var response = await _client.PostAsJsonAsync("api/chat", new
        {
            model = _options.Model,
            stream = false,
            think = false,
            format = "json",
            messages = new[]
            {
                new
                {
                    role = "system",
                    content = """
                        Clasifica la solicitud comercial. Responde solo JSON con "tipo" y "busqueda".
                        tipo debe ser uno de: precio, cotizacion, buscar_cotizacion, inventario, ventas, desconocido.
                        Usa precio para consultar precio de un producto; busqueda debe contener solo su SKU o descripción.
                        Usa cotizacion para iniciar una cotización nueva; buscar_cotizacion para consultar cotizaciones existentes.
                        Usa inventario para existencias o stock y ventas para ventas, compras o pedidos.
                        Para los demás casos usa desconocido. No respondas la pregunta ni inventes datos.
                        """
                },
                new { role = "user", content = mensaje }
            },
            options = new { temperature = 0.0, num_predict = 256 }
        }, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<OllamaRespuesta>(cancellationToken);
        if (string.IsNullOrWhiteSpace(payload?.Message?.Content))
        {
            throw new InvalidOperationException("Ollama devolvió una respuesta vacía.");
        }

        var intention = JsonSerializer.Deserialize<AsistenteIntencion>(
            payload.Message.Content, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (intention is null || intention.Tipo is not
            ("precio" or "cotizacion" or "buscar_cotizacion" or "inventario" or "ventas" or "desconocido"))
        {
            throw new InvalidOperationException("Ollama devolvió una intención no válida.");
        }

        return intention;
    }

    private sealed class OllamaRespuesta
    {
        public OllamaMensaje? Message { get; set; }
    }

    private sealed class OllamaMensaje
    {
        public string? Content { get; set; }
    }
}

public sealed class AsistenteIntencion
{
    public string? Tipo { get; set; }
    public string? Busqueda { get; set; }
}
