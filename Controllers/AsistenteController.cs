using CotizadorIA.Data;
using CotizadorIA.Services;
using CotizadorIA;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.Text.Json;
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

        switch (intention.Tipo)
        {
            case "cotizacion":
                return Json(new { tipo = "cotizacion", mensaje = _localizer["Vamos a preparar la cotización paso a paso."].Value });
            case "buscar_cotizacion":
                return Json(new { tipo = "buscar_cotizacion", mensaje = _localizer["Puedes consultar y filtrar las cotizaciones existentes."].Value });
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
}

public sealed class ConsultaCotizacionConversacion
{
    public string Mensaje { get; set; } = string.Empty;
    public string CampoPendiente { get; set; } = string.Empty;
}
