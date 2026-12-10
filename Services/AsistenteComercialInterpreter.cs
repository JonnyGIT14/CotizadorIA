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
                        tipo debe ser uno de: precio, precio_maximo, cotizacion, buscar_cotizacion, inventario, ventas, desconocido.
                        Usa precio para consultar precio de un producto; busqueda debe contener solo su SKU o descripción.
                        Usa precio_maximo para preguntar el precio o producto más caro; busqueda contiene solo el SKU o descripción del producto si se pide un subconjunto, o está vacía para todo el catálogo.
                        Usa cotizacion para iniciar una cotización nueva; buscar_cotizacion para consultar cotizaciones existentes.
                        Usa inventario para existencias o stock y ventas para ventas, compras o pedidos.
                        Para los demás casos usa desconocido. No respondas la pregunta ni inventes datos.
                        Ejemplos:
                        "dime cual es el precio mas caro de todos los productos que tenemos?" -> {"tipo":"precio_maximo","busqueda":""}
                        "¿Cuál es el producto más caro del catálogo?" -> {"tipo":"precio_maximo","busqueda":""}
                        "¿Cuánto cuesta SKU-123?" -> {"tipo":"precio","busqueda":"SKU-123"}
                        "¿Cuál es la manguera más cara?" -> {"tipo":"precio_maximo","busqueda":"manguera"}
                        "¿Cuál es el producto de riego más caro?" -> {"tipo":"precio_maximo","busqueda":"riego"}
                        "Quiero crear una cotización nueva" -> {"tipo":"cotizacion","busqueda":""}
                        "Quiero consultar mis cotizaciones anteriores" -> {"tipo":"buscar_cotizacion","busqueda":""}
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
            ("precio" or "precio_maximo" or "cotizacion" or "buscar_cotizacion" or "inventario" or "ventas" or "desconocido"))
        {
            throw new InvalidOperationException("Ollama devolvió una intención no válida.");
        }

        return intention;
    }

    public async Task<DatosConversacionCotizacion> InterpretarCotizacionAsync(
        string mensaje, string campoPendiente, CancellationToken cancellationToken)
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
                        Extrae solamente los datos que el usuario indique explícitamente para una cotización.
                        Responde JSON con las claves cliente, cultivo, fechaCotizacion, fechaVigencia,
                        tipoCambio, descuento, aplicarIva, proyectoGrowSphere, observaciones y productos.
                        Los campos no indicados deben ser null; productos debe ser un arreglo vacío si no se indican.
                        cliente y cultivo son nombres o códigos escritos por el usuario, nunca IDs.
                        Cada producto tiene busqueda (SKU o descripción), cantidad (número o null) y accion:
                        agregar, reemplazar o quitar. Usa agregar salvo que pida cambiar o quitar un producto.
                        Las fechas deben estar en formato AAAA-MM-DD; interpreta fechas relativas a la fecha de hoy indicada.
                        aplicarIva y proyectoGrowSphere son booleanos o null; descuento y tipoCambio son números o null.
                        Para indicar que no hay observaciones o condiciones de pago usa una cadena vacía.
                        No inventes productos, cantidades, fechas ni valores. No respondas preguntas ni ejecutes acciones.
                        El campo pendiente indica el contexto de una respuesta breve, no un dato ya proporcionado.
                        """
                },
                new { role = "user", content = $"Hoy: {DateTime.Today:yyyy-MM-dd}. Campo pendiente: {campoPendiente}. Mensaje: {mensaje}" }
            },
            options = new { temperature = 0.0, num_predict = 512 }
        }, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<OllamaRespuesta>(cancellationToken);
        if (string.IsNullOrWhiteSpace(payload?.Message?.Content))
        {
            throw new InvalidOperationException("Ollama devolvió una respuesta vacía.");
        }

        return JsonSerializer.Deserialize<DatosConversacionCotizacion>(
            payload.Message.Content, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Ollama devolvió datos de cotización no válidos.");
    }

    public async Task<DatosCotizacionInterpretados> ExtraerCotizacionAsync(
        string mensaje,
        CancellationToken cancellationToken)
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
                        Extrae solo datos explícitos de una solicitud de cotización.
                        Devuelve únicamente JSON con cliente, cultivo y productos.
                        Cliente y cultivo son texto literal de la solicitud o null.
                        Productos es una lista de objetos con sku, descripcion y cantidad.
                        SKU y descripción son texto literal de la solicitud o null.
                        Cantidad es un número o null; si no se indica, usa null.
                        No inventes datos, no generes precios y no agregues productos no mencionados.
                        Ejemplos:
                        "Cotiza 25 SKU-XYZ-987 para Cliente Ficticio cultivo Tomate"
                        -> {"cliente":"Cliente Ficticio","cultivo":"Tomate","productos":[{"sku":"SKU-XYZ-987","descripcion":null,"cantidad":25}]}
                        "Quiero 12 piezas de manguera para Empresa Ejemplo"
                        -> {"cliente":"Empresa Ejemplo","cultivo":null,"productos":[{"sku":null,"descripcion":"manguera","cantidad":12}]}
                        "Cotiza SKU-ABC-123"
                        -> {"cliente":null,"cultivo":null,"productos":[{"sku":"SKU-ABC-123","descripcion":null,"cantidad":null}]}
                        """
                },
                new { role = "user", content = mensaje }
            },
            options = new { temperature = 0.0, num_predict = 1024 }
        }, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<OllamaRespuesta>(cancellationToken);
        if (string.IsNullOrWhiteSpace(payload?.Message?.Content))
        {
            throw new InvalidOperationException("Ollama devolvió una respuesta vacía.");
        }

        var datos = JsonSerializer.Deserialize<DatosCotizacionInterpretados>(
            payload.Message.Content, new JsonSerializerOptions(JsonSerializerDefaults.Web));
        if (datos?.Productos is null || datos.Productos.Count > 30
            || datos.Productos.Any(producto => producto is null))
        {
            throw new InvalidOperationException("Ollama devolvió datos de cotización no válidos.");
        }

        return datos;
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

public sealed class DatosConversacionCotizacion
{
    public string? Cliente { get; set; }
    public string? Cultivo { get; set; }
    public string? FechaCotizacion { get; set; }
    public string? FechaVigencia { get; set; }
    public decimal? TipoCambio { get; set; }
    public decimal? Descuento { get; set; }
    public bool? AplicarIva { get; set; }
    public bool? ProyectoGrowSphere { get; set; }
    public string? Observaciones { get; set; }
    public List<ProductoConversacionCotizacion>? Productos { get; set; }
}

public sealed class ProductoConversacionCotizacion
{
    public string? Busqueda { get; set; }
    public decimal? Cantidad { get; set; }
    public string? Accion { get; set; }
}

public sealed record DatosCotizacionInterpretados
{
    public string? Cliente { get; init; }
    public string? Cultivo { get; init; }
    public IReadOnlyList<ProductoInterpretado>? Productos { get; init; }
}

public sealed record ProductoInterpretado
{
    public string? Sku { get; init; }
    public string? Descripcion { get; init; }
    public decimal? Cantidad { get; init; }
}
