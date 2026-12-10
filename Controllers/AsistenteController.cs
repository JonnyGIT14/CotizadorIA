using CotizadorIA.Data;
using CotizadorIA.Services;
using CotizadorIA;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Claims;
using Microsoft.Extensions.Localization;

namespace CotizadorIA.Controllers;

[Authorize(Roles = "Administrador,Customer Services,Ejecutivo Comercial,Gerente comercial")]
public class AsistenteController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly AsistenteComercialInterpreter _interpreter;
    private readonly ILogger<AsistenteController> _logger;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public AsistenteController(
        ApplicationDbContext context,
        AsistenteComercialInterpreter interpreter,
        ILogger<AsistenteController> logger,
        IStringLocalizer<SharedResource> localizer)
    {
        _context = context;
        _interpreter = interpreter;
        _logger = logger;
        _localizer = localizer;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Consultar([FromBody] ConsultaAsistente request, CancellationToken cancellationToken)
    {
        if (request is null || string.IsNullOrWhiteSpace(request.Mensaje) || request.Mensaje.Length > 2000)
        {
            return BadRequest(_localizer["Escribe una consulta de hasta 2000 caracteres."].Value);
        }

        if (request.ContextoCalculo is not null && !CalculoRiegoAsistente.ContextoValido(request.ContextoCalculo))
        {
            return BadRequest(_localizer["El contexto de cálculo no es válido. Inicia una nueva consulta."].Value);
        }

        var mensaje = request.Mensaje.Trim();
        if (request.ContextoCalculo?.Propuesta is { } propuesta
            && Regex.IsMatch(mensaje, @"^(?:s[ií]|correcto|confirmo|de acuerdo)[.!]?$",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            return ConfirmarCalculoRiego(propuesta);
        }

        if (request.ContextoCalculo?.Propuesta is not null
            && Regex.IsMatch(mensaje, @"^no[.!]?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            request.ContextoCalculo.Propuesta = null;
            return Json(new
            {
                tipo = "calculo_riego",
                mensaje = _localizer["Indica qué dato o supuesto deseas corregir, con su unidad."].Value,
                contextoCalculo = request.ContextoCalculo
            });
        }

        AsistenteIntencion intention;
        try
        {
            intention = await _interpreter.InterpretarAsync(request.Mensaje.Trim(), cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "No fue posible interpretar la consulta del asistente comercial.");
            return StatusCode(503, _localizer["Asistente Virtual no disponible por el momento"].Value);
        }

        if (request.ContextoCalculo is not null && intention.Tipo is "calculo" or "desconocido")
        {
            return await ConsultarRiegoAsync(request.ContextoCalculo, mensaje, cancellationToken);
        }

        switch (intention.Tipo)
        {
            case "cotizacion":
                return Json(new { tipo = "cotizacion", mensaje = _localizer["Vamos a preparar la cotización paso a paso."].Value });
            case "buscar_cotizacion":
                return await ConsultarCotizacionesAsync(intention, request, cancellationToken);
            case "calculo":
                if (!CalculadoraAsistente.IntentarCalcular(intention.Expresion, mensaje, out _)
                    && Regex.IsMatch(mensaje, @"\b(?:l[ií]neas?|tubos?|tuber[ií]as?|tramos?)\b",
                        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
                {
                    return await ConsultarRiegoAsync(null, mensaje, cancellationToken);
                }
                return ConsultarCalculo(intention, mensaje);
            case "inventario":
                return Json(new { tipo = "informacion", mensaje = _localizer["No hay datos de inventario o existencias disponibles en el sistema."].Value });
            case "ventas":
                return Json(new { tipo = "informacion", mensaje = _localizer["El sistema gestiona cotizaciones; no dispone de datos de ventas o pedidos."].Value });
            case "precio_maximo":
                var filtroMaximo = intention.Busqueda?.Trim();
                if (!string.IsNullOrEmpty(filtroMaximo)
                    && (filtroMaximo.Length > 100 || !request.Mensaje.Contains(filtroMaximo, StringComparison.OrdinalIgnoreCase)))
                {
                    return Json(new { tipo = "informacion", mensaje = _localizer["Indica el SKU o una descripción del producto que deseas consultar."].Value });
                }

                var catalogo = _context.Productos.AsNoTracking()
                    .Where(x => x.Activo && x.Subfamilia.Activa && x.Subfamilia.Familia.Activa);
                if (!string.IsNullOrEmpty(filtroMaximo))
                {
                    var busquedaMaximo = filtroMaximo.ToLowerInvariant();
                    catalogo = catalogo.Where(x => x.CodigoCatalogo.ToLower().Contains(busquedaMaximo)
                        || x.Descripcion.ToLower().Contains(busquedaMaximo));
                }

                var preciosMayores = await catalogo
                    .OrderByDescending(x => x.PrecioLista)
                    .ThenBy(x => x.CodigoCatalogo)
                    .Select(x => new { sku = x.CodigoCatalogo, descripcion = x.Descripcion, unidad = x.Unidad, precioLista = x.PrecioLista })
                    .Take(11)
                    .ToListAsync(cancellationToken);
                var empatados = preciosMayores.Count == 0
                    ? preciosMayores
                    : preciosMayores.Where(x => x.precioLista == preciosMayores[0].precioLista).ToList();
                return Json(new
                {
                    tipo = "precio",
                    mensaje = empatados.Count == 0
                        ? _localizer["No encontré productos activos con esos datos."].Value
                        : empatados.Count > 10
                            ? _localizer["Este es el precio de lista más alto en USD entre los productos consultados. Hay más de 10 productos con este mismo precio; el precio para un cliente puede variar según sus factores."].Value
                            : _localizer["Este es el precio de lista más alto en USD entre los productos consultados; el precio para un cliente puede variar según sus factores."].Value,
                    productos = empatados.Take(10),
                    hayMas = false
                });
            case "precio":
                var term = intention.Busqueda?.Trim();
                if (string.IsNullOrWhiteSpace(term) || term.Length > 100)
                {
                    return Json(new { tipo = "informacion", mensaje = _localizer["Indica el SKU o una descripción del producto que deseas consultar."].Value });
                }

                var search = term.ToLowerInvariant();
                var productos = await _context.Productos.AsNoTracking()
                    .Where(x => x.Activo && x.Subfamilia.Activa && x.Subfamilia.Familia.Activa
                        && (x.CodigoCatalogo.ToLower().Contains(search) || x.Descripcion.ToLower().Contains(search)))
                    .OrderBy(x => x.CodigoCatalogo)
                    .Select(x => new { sku = x.CodigoCatalogo, descripcion = x.Descripcion, unidad = x.Unidad, precioLista = x.PrecioLista })
                    .Take(11)
                    .ToListAsync(cancellationToken);
                return Json(new
                {
                    tipo = "precio",
                    mensaje = productos.Count == 0
                        ? _localizer["No encontré productos activos con esos datos."].Value
                        : _localizer["Estos son los precios de lista en USD; el precio para un cliente puede variar según sus factores."].Value,
                    productos = productos.Take(10),
                    hayMas = productos.Count > 10
                });
            default:
                return Json(new { tipo = "informacion", mensaje = _localizer["Puedo ayudarte a consultar precios o preparar una cotización. Describe lo que necesitas."].Value });
        }

    }

    private async Task<IActionResult> ConsultarCotizacionesAsync(
        AsistenteIntencion intention, ConsultaAsistente request, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            return Challenge();
        }

        if (Regex.IsMatch(request.Mensaje,
            @"\b(?:hoy|ayer|mañana|d[ií]as?|semanas?|mes(?:es)?|años?|anios?|enero|febrero|marzo|abril|mayo|junio|julio|agosto|septiembre|octubre|noviembre|diciembre)\b|\b\d{1,4}[\/-]\d{1,2}[\/-]\d{1,4}\b",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            return Json(new { tipo = "informacion", mensaje = _localizer["Los filtros por fecha aún no están disponibles en el asistente; utiliza la tabla de cotizaciones."].Value });
        }

        var termino = intention.Busqueda?.Trim();
        if ((!string.IsNullOrEmpty(termino)
                && (termino.Length > 100 || !request.Mensaje.Contains(termino, StringComparison.OrdinalIgnoreCase)))
            || intention.Orden is not (null or "" or "reciente" or "antigua" or "lista")
            || intention.Operacion is not (null or "" or "contar" or "listar"))
        {
            return Json(new { tipo = "informacion", mensaje = _localizer["No pude interpretar los filtros. Indica un folio o cliente y vuelve a intentarlo."].Value });
        }

        var consulta = _context.Cotizaciones.AsNoTracking();
        if (intention.SoloMias == true)
        {
            consulta = consulta.Where(x => x.UsuarioId == usuarioId);
        }
        if (intention.UsaContexto == true)
        {
            if (request.ContextoCotizacionId is not > 0)
            {
                return Json(new { tipo = "informacion", mensaje = _localizer["Indica el folio de la cotización que deseas consultar."].Value });
            }
            consulta = consulta.Where(x => x.Id == request.ContextoCotizacionId);
        }
        if (!string.IsNullOrWhiteSpace(termino))
        {
            var filtro = termino.ToLowerInvariant();
            consulta = consulta.Where(x => x.Folio.ToLower().Contains(filtro)
                || x.NombreCliente.ToLower().Contains(filtro));
        }

        if (intention.Operacion == "contar")
        {
            var cantidad = await consulta.CountAsync(cancellationToken);
            return Json(new { tipo = "informacion", mensaje = _localizer["Cotizaciones encontradas: {0}.", cantidad].Value });
        }

        var ordenada = intention.Orden == "antigua"
            ? consulta.OrderBy(x => x.FechaCreacion).ThenBy(x => x.Id)
            : consulta.OrderByDescending(x => x.FechaCreacion).ThenByDescending(x => x.Id);
        var limite = intention.Orden is "reciente" or "antigua" || intention.UsaContexto == true ? 1 : 5;
        var cotizaciones = await ordenada.Take(limite + 1)
            .Select(x => new { x.Id, x.Folio, x.NombreCliente, x.FechaCreacion, x.FechaCotizacion, x.Total, x.Moneda })
            .ToListAsync(cancellationToken);
        var hayMas = cotizaciones.Count > limite && limite > 1;
        var resultados = cotizaciones.Take(limite).Select(x => new
        {
            x.Id,
            x.Folio,
            cliente = x.NombreCliente,
            x.FechaCreacion,
            x.FechaCotizacion,
            x.Total,
            x.Moneda,
            url = Url.Action("Details", "Cotizacion", new { id = x.Id })
        }).ToList();
        return Json(new
        {
            tipo = "buscar_cotizacion",
            mensaje = resultados.Count == 0
                ? _localizer["No encontré cotizaciones con esos datos."].Value
                : hayMas
                    ? _localizer["Estas son las primeras cinco cotizaciones encontradas, ordenadas por fecha de creación."].Value
                    : _localizer["Estas son las cotizaciones encontradas, ordenadas por fecha de creación."].Value,
            cotizaciones = resultados,
            hayMas,
            contextoCotizacionId = resultados.Count == 1 ? resultados[0].Id : (int?)null
        });
    }

    private IActionResult ConsultarCalculo(AsistenteIntencion intention, string mensaje)
    {
        if (CalculadoraAsistente.IntentarCalcular(intention.Expresion, mensaje, out var resultado))
        {
            return Json(new
            {
                tipo = "informacion",
                mensaje = _localizer["Resultado de {0}: {1}. Verifica las unidades y los criterios de diseño.", intention.Expresion!, resultado].Value
            });
        }

        var aclaracion = intention.Aclaracion?.Trim();
        var pregunta = !string.IsNullOrWhiteSpace(aclaracion) && aclaracion.Length <= 400
            && aclaracion.EndsWith('?') && !aclaracion.Any(char.IsDigit)
                ? aclaracion
                : _localizer["Para ayudarte, indica qué deseas calcular, las medidas, unidades y la fórmula o criterio que debemos utilizar."].Value;
        return Json(new { tipo = "informacion", mensaje = pregunta });
    }

    private async Task<IActionResult> ConsultarRiegoAsync(
        ContextoCalculoRiego? contexto, string mensaje, CancellationToken cancellationToken)
    {
        var mensajes = contexto?.Mensajes?.ToList() ?? [];
        if (mensajes.Count >= 6)
        {
            return Json(new { tipo = "informacion", mensaje = _localizer["Se alcanzó el límite de mensajes para este cálculo. Inicia una nueva consulta."].Value });
        }
        mensajes.Add(mensaje);

        DatosCalculoRiego datos;
        try
        {
            datos = await _interpreter.InterpretarCalculoRiegoAsync(mensajes, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "No fue posible interpretar las medidas del cálculo de riego.");
            return StatusCode(503, _localizer["Asistente Virtual no disponible por el momento"].Value);
        }

        var propuesta = CalculoRiegoAsistente.CrearPropuesta(datos, mensajes);
        var contextoNuevo = new ContextoCalculoRiego { Mensajes = mensajes, Propuesta = propuesta };
        if (propuesta is null)
        {
            return Json(new
            {
                tipo = "calculo_riego",
                mensaje = _localizer["¿Son líneas paralelas o tramos de tubo? Indica el ancho a cubrir y la separación máxima entre líneas, o el largo total y la longitud de cada tramo, con unidades."].Value,
                contextoCalculo = contextoNuevo
            });
        }

        var pregunta = propuesta.Tipo == "paralelas"
            ? _localizer["Interpreté un ancho de {0} m y una separación máxima de {1} m. Supongo una línea en cada extremo. Fórmula: redondear hacia arriba (ancho / separación máxima) + 1. ¿Confirmas los datos y supuestos? Responde sí o indica la corrección.", propuesta.LongitudMetros, propuesta.SeparacionMetros].Value
            : _localizer["Interpreté un largo total de {0} m y tramos de {1} m. Supongo que se pueden cortar y no hay desperdicio adicional. Fórmula: redondear hacia arriba (largo total / longitud del tramo). ¿Confirmas los datos y supuestos? Responde sí o indica la corrección.", propuesta.LongitudMetros, propuesta.SeparacionMetros].Value;
        return Json(new { tipo = "calculo_riego", mensaje = pregunta, contextoCalculo = contextoNuevo });
    }

    private IActionResult ConfirmarCalculoRiego(PropuestaCalculoRiego propuesta)
    {
        if (!CalculoRiegoAsistente.TryCalcular(propuesta, out var cantidad))
        {
            return Json(new { tipo = "informacion", mensaje = _localizer["El cálculo supera el límite permitido. Revisa las medidas y comienza una nueva consulta."].Value });
        }

        var mensaje = propuesta.Tipo == "paralelas"
            ? _localizer["Estimación: {0} líneas. Fórmula: redondear hacia arriba ({1} m / {2} m) + 1, con una línea en cada extremo y separación máxima de {2} m. Verifica el diseño hidráulico antes de usar este resultado.", cantidad, propuesta.LongitudMetros, propuesta.SeparacionMetros].Value
            : _localizer["Estimación: {0} tramos. Fórmula: redondear hacia arriba ({1} m / {2} m), permitiendo cortes y sin desperdicio adicional. Verifica el diseño hidráulico antes de usar este resultado.", cantidad, propuesta.LongitudMetros, propuesta.SeparacionMetros].Value;
        return Json(new { tipo = "informacion", mensaje });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> InterpretarCotizacion(
        [FromBody] ConsultaCotizacionConversacion request, CancellationToken cancellationToken)
    {
        var campos = new[] { "cliente", "productos", "cultivo", "vigencia", "tipoCambio", "descuento", "iva", "observaciones", "general" };
        if (request is null || string.IsNullOrWhiteSpace(request.Mensaje) || request.Mensaje.Length > 2000
            || !campos.Contains(request.CampoPendiente))
        {
            return BadRequest(_localizer["Escribe una consulta de hasta 2000 caracteres."].Value);
        }

        try
        {
            var datos = await _interpreter.InterpretarCotizacionAsync(
                request.Mensaje.Trim(), request.CampoPendiente, cancellationToken);
            return Json(datos);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or InvalidOperationException)
        {
            _logger.LogWarning(ex, "No fue posible interpretar los datos de la cotización.");
            return StatusCode(503, _localizer["Asistente Virtual no disponible por el momento"].Value);
        }
    }
}

public sealed class ConsultaAsistente
{
    [Required]
    [StringLength(2000)]
    public string Mensaje { get; set; } = string.Empty;
    public int? ContextoCotizacionId { get; set; }
    public ContextoCalculoRiego? ContextoCalculo { get; set; }
}

public sealed class ConsultaCotizacionConversacion
{
    public string Mensaje { get; set; } = string.Empty;
    public string CampoPendiente { get; set; } = string.Empty;
}
