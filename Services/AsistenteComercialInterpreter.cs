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
                        Clasifica la solicitud comercial. Responde solo JSON.
                        tipo debe ser uno de: precio, precio_maximo, cotizacion, buscar_cotizacion, calculo, inventario, ventas, desconocido.
                        Usa precio para consultar precio de un producto; busqueda debe contener solo su SKU o descripción.
                        Usa precio_maximo para preguntar el precio o producto más caro; busqueda contiene solo el SKU o descripción del producto si se pide un subconjunto, o está vacía para todo el catálogo.
                        Usa cotizacion para iniciar una cotización nueva; buscar_cotizacion para consultar cotizaciones existentes.
                        En buscar_cotizacion, orden es reciente, antigua o lista; operacion es contar o listar.
                        busqueda es el folio o nombre de cliente escrito literalmente, o vacía si no hay filtro.
                        soloMias es true solo si el usuario pide sus propias cotizaciones.
                        usaContexto es true solo si pregunta por la cotización anteriormente mostrada.
                        Usa calculo para preguntas de cálculo o dimensionamiento.
                        Si el usuario indica explícitamente una operación aritmética, expresion contiene esa operación con números y +, -, *, / y paréntesis.
                        No inventes fórmulas, cifras, dimensiones ni criterios. Para dimensionamiento sin fórmula explícita deja expresion vacía y solicita los datos necesarios en aclaracion, como una pregunta breve.
                        Usa inventario para existencias o stock y ventas para ventas, compras o pedidos.
                        Para los demás casos usa desconocido. No respondas la pregunta ni inventes datos.
                        Ejemplos:
                        "dime cual es el precio mas caro de todos los productos que tenemos?" -> {"tipo":"precio_maximo","busqueda":""}
                        "¿Cuál es el producto más caro del catálogo?" -> {"tipo":"precio_maximo","busqueda":""}
                        "¿Cuánto cuesta SKU-123?" -> {"tipo":"precio","busqueda":"SKU-123"}
                        "¿Cuál es la manguera más cara?" -> {"tipo":"precio_maximo","busqueda":"manguera"}
                        "¿Cuál es el producto de riego más caro?" -> {"tipo":"precio_maximo","busqueda":"riego"}
                        "Quiero crear una cotización nueva" -> {"tipo":"cotizacion","busqueda":""}
                        "Quiero consultar mis cotizaciones anteriores" -> {"tipo":"buscar_cotizacion","busqueda":"","orden":"lista","soloMias":true}
                        "Muéstrame mis cotizaciones" -> {"tipo":"buscar_cotizacion","busqueda":"","orden":"lista","soloMias":true}
                        "¿Cuál es la cotización más reciente?" -> {"tipo":"buscar_cotizacion","orden":"reciente","operacion":"listar","busqueda":""}
                        "¿Cuál fue mi última cotización?" -> {"tipo":"buscar_cotizacion","orden":"reciente","soloMias":true}
                        "¿Cuántas cotizaciones he hecho?" -> {"tipo":"buscar_cotizacion","operacion":"contar","soloMias":true}
                        "¿Cuántas cotizaciones tiene Cliente Norte?" -> {"tipo":"buscar_cotizacion","operacion":"contar","busqueda":"Cliente Norte"}
                        "¿De qué cliente es?" -> {"tipo":"buscar_cotizacion","usaContexto":true}
                        "Calcula 120 / 4" -> {"tipo":"calculo","expresion":"120 / 4"}
                        "Divide 100 entre 5" -> {"tipo":"calculo","expresion":"100 / 5"}
                        "¿Cuántas líneas de tubo necesito para 100 metros?" -> {"tipo":"calculo","expresion":"","aclaracion":"¿Son líneas paralelas o tramos de tubo y qué medidas y separación necesitas usar?"}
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
            ("precio" or "precio_maximo" or "cotizacion" or "buscar_cotizacion" or "calculo" or "inventario" or "ventas" or "desconocido"))
        {
            throw new InvalidOperationException("Ollama devolvió una intención no válida.");
        }

        return intention;
    }

    public async Task<DatosCalculoRiego> InterpretarCalculoRiegoAsync(
        IReadOnlyList<string> mensajes, CancellationToken cancellationToken)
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
                        Extrae datos para un cálculo preliminar de riego. Devuelve solo JSON con tipo, longitud y separacion.
                        tipo es "paralelas", "tramos" o null, solo si el usuario lo indica explícitamente.
                        longitud es el texto literal con número y unidad del ancho a cubrir para líneas paralelas,
                        o del largo total a cubrir para tramos. separacion es el texto literal con número y unidad
                        de separación entre líneas o longitud de cada tramo. Si no está explícito, usa null.
                        No calcules ni inventes datos. Si una medida es ambigua, usa null.
                        Si el usuario corrige un dato, prioriza la corrección más reciente.
                        Ejemplos:
                        "Líneas paralelas en 100 m de ancho, separadas cada 2 m"
                        -> {"tipo":"paralelas","longitud":"100 m","separacion":"2 m"}
                        "Son tramos, cubre 100 m y cada tubo mide 6 m"
                        -> {"tipo":"tramos","longitud":"100 m","separacion":"6 m"}
                        "Necesito líneas de tubo para 100 metros"
                        -> {"tipo":null,"longitud":"100 metros","separacion":null}
                        """
                },
                new { role = "user", content = string.Join("\n", mensajes) }
            },
            options = new { temperature = 0.0, num_predict = 256 }
        }, cancellationToken);
        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<OllamaRespuesta>(cancellationToken);
        if (string.IsNullOrWhiteSpace(payload?.Message?.Content))
        {
            throw new InvalidOperationException("Ollama devolvió una respuesta vacía.");
        }

        return JsonSerializer.Deserialize<DatosCalculoRiego>(
            payload.Message.Content, new JsonSerializerOptions(JsonSerializerDefaults.Web))
            ?? throw new InvalidOperationException("Ollama devolvió medidas no válidas.");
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
    public string? Orden { get; set; }
    public string? Operacion { get; set; }
    public bool? SoloMias { get; set; }
    public bool? UsaContexto { get; set; }
    public string? Expresion { get; set; }
    public string? Aclaracion { get; set; }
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
