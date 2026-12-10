using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using CotizadorIA.Data;
using CotizadorIA.Filters;
using CotizadorIA.Models;
using CotizadorIA.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net.Http;
using System.Security.Claims;
using CotizadorIA;
using Microsoft.Extensions.Localization;
using Microsoft.AspNetCore.DataProtection;

namespace CotizadorIA.Controllers;

[Authorize(Roles = "Administrador,Customer Services,Ejecutivo Comercial,Gerente comercial")]
public class CotizacionController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly CotizacionCalculator _calculator;
    private readonly FrankfurterExchangeRateService _exchangeRateService;
    private readonly ILogger<CotizacionController> _logger;
    private readonly IQuotationAssistant _quotationAssistant;
    private readonly IQuotationChatAssistant _quotationChatAssistant;
    private readonly AsistenteComercialInterpreter _asistenteComercial;
    private readonly IStringLocalizer<SharedResource> _localizer;
    private readonly ITimeLimitedDataProtector _previewProtector;

    public CotizacionController(
        ApplicationDbContext context,
        CotizacionCalculator calculator,
        FrankfurterExchangeRateService exchangeRateService,
        ILogger<CotizacionController> logger,
        IQuotationAssistant quotationAssistant,
        IQuotationChatAssistant quotationChatAssistant,
        AsistenteComercialInterpreter asistenteComercial,
        IStringLocalizer<SharedResource> localizer,
        IDataProtectionProvider dataProtectionProvider)
    {
        _context = context;
        _calculator = calculator;
        _exchangeRateService = exchangeRateService;
        _logger = logger;
        _quotationAssistant = quotationAssistant;
        _quotationChatAssistant = quotationChatAssistant;
        _asistenteComercial = asistenteComercial;
        _localizer = localizer;
        _previewProtector = dataProtectionProvider.CreateProtector("CotizadorIA.CotizacionAsistida.v1")
            .ToTimeLimitedDataProtector();
    }

    public async Task<IActionResult> Index(
        string? usuario,
        string? sku,
        string? cultivo,
        string? cliente,
        string? zona,
        DateTime? fechaDesde,
        DateTime? fechaHasta,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            return Challenge();
        }

        var puedeFiltrarPorUsuario = PuedeVerTodasLasCotizaciones();
        IReadOnlyList<UsuarioCotizacionFiltroViewModel> usuarios =
            Array.Empty<UsuarioCotizacionFiltroViewModel>();
        var busquedaUsuario = usuario?.Trim();
        var usuariosCoincidentes = 0;
        if (puedeFiltrarPorUsuario)
        {
            usuarios = await ObtenerUsuariosFiltroAsync(cancellationToken);
        }

        var consulta = CrearConsultaCotizaciones(usuarioId);
        if (puedeFiltrarPorUsuario && !string.IsNullOrWhiteSpace(busquedaUsuario))
        {
            consulta = FiltrarPorUsuario(consulta, usuarios, busquedaUsuario, out usuariosCoincidentes);
        }

        var cultivosDisponibles = await _context.Cultivos
            .AsNoTracking()
            .Select(x => x.Nombre)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);
        var clientesDisponibles = await _context.Clientes
            .AsNoTracking()
            .Select(x => x.Nombre)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);
        var skusDisponibles = await consulta
            .SelectMany(x => x.Detalles)
            .Select(x => x.CodigoCatalogo)
            .Distinct()
            .OrderBy(x => x)
            .ToListAsync(cancellationToken);

        var zonaSeleccionada = zona?.Trim();
        var rangoFechasInvalido = fechaDesde.HasValue
            && fechaHasta.HasValue
            && fechaDesde.Value.Date > fechaHasta.Value.Date;
        if (rangoFechasInvalido)
        {
            ModelState.AddModelError(
                nameof(fechaHasta),
                "La fecha final debe ser igual o posterior a la fecha inicial.");
            consulta = consulta.Where(_ => false);
        }
        else
        {
            consulta = AplicarFiltrosCotizacion(
                consulta,
                zonaSeleccionada,
                fechaDesde,
                fechaHasta);
        }

        var busquedaSku = sku?.Trim();
        var busquedaCultivo = cultivo?.Trim();
        var busquedaCliente = cliente?.Trim();
        var lineas = await AplicarFiltrosLinea(
                ProyectarLineas(consulta),
                busquedaSku,
                busquedaCultivo,
                busquedaCliente)
            .ToListAsync(cancellationToken);
        var model = new CotizacionIndexViewModel
        {
            Lineas = lineas,
            Usuarios = usuarios,
            CultivosDisponibles = cultivosDisponibles,
            ClientesDisponibles = clientesDisponibles,
            SkusDisponibles = skusDisponibles,
            BusquedaUsuario = puedeFiltrarPorUsuario ? busquedaUsuario : null,
            BusquedaSku = busquedaSku,
            BusquedaCultivo = busquedaCultivo,
            BusquedaCliente = busquedaCliente,
            ZonaSeleccionada = zonaSeleccionada,
            FechaDesde = fechaDesde,
            FechaHasta = fechaHasta,
            UsuariosCoincidentes = usuariosCoincidentes,
            MostrarFiltroUsuarios = puedeFiltrarPorUsuario,
            PuedeExportarExcel = puedeFiltrarPorUsuario
        };
        if (TempData["QuoteWarnings"] is string avisosJson)
        {
            ViewBag.Avisos = JsonSerializer.Deserialize<List<string>>(avisosJson) ?? new List<string>();
        }

        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = "Administrador,Customer Services,Ejecutivo Comercial,Gerente comercial")]
    public async Task<IActionResult> Exportar(
        string? usuario,
        string? sku,
        string? cultivo,
        string? cliente,
        string? zona,
        DateTime? fechaDesde,
        DateTime? fechaHasta,
        CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            return Challenge();
        }

        if (fechaDesde.HasValue
            && fechaHasta.HasValue
            && fechaDesde.Value.Date > fechaHasta.Value.Date)
        {
            return BadRequest("La fecha final debe ser igual o posterior a la fecha inicial.");
        }

        var consulta = CrearConsultaCotizaciones(usuarioId);
        var busquedaUsuario = usuario?.Trim();
        if (PuedeVerTodasLasCotizaciones() && !string.IsNullOrWhiteSpace(busquedaUsuario))
        {
            var usuarios = await ObtenerUsuariosFiltroAsync(cancellationToken);
            consulta = FiltrarPorUsuario(consulta, usuarios, busquedaUsuario, out _);
        }

        consulta = AplicarFiltrosCotizacion(
            consulta,
            zona?.Trim(),
            fechaDesde,
            fechaHasta);
        var lineas = await AplicarFiltrosLinea(
                ProyectarLineas(consulta),
                sku?.Trim(),
                cultivo?.Trim(),
                cliente?.Trim())
            .ToListAsync(cancellationToken);

        var encabezados = new[]
        {
            _localizer["Folio"].Value,
            _localizer["Zona"].Value,
            _localizer["Cliente"].Value,
            _localizer["Vendedor"].Value,
            _localizer["Fecha"].Value,
            _localizer["Cultivo"].Value,
            _localizer["Grupo de cultivo"].Value,
            _localizer["Familia de producto"].Value,
            _localizer["SKU / código"].Value,
            _localizer["Descripción"].Value,
            _localizer["QTY"].Value,
            _localizer["PU"].Value,
            _localizer["Descuento"].Value,
            _localizer["Total (USD)"].Value
        };
        return File(
            CotizacionExcelExporter.Crear(
                lineas,
                encabezados,
                _localizer["Cotizaciones"].Value),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"{_localizer["Cotizaciones"].Value}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.xlsx");
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken, bool asistida = false)
    {
        var model = await CrearModeloInicialAsync(cancellationToken);
        await CargarOpcionesAsync(cancellationToken);
        return asistida ? View("CreateGuided", model) : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PrepararAsistida(string? mensaje, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(mensaje) || mensaje.Length > 2000)
        {
            return BadRequest(_localizer["Escribe una consulta de hasta 2000 caracteres."].Value);
        }

        var model = await CrearModeloInicialAsync(cancellationToken);
        var opciones = await CargarOpcionesAsync(cancellationToken);
        var avisos = new List<string>();
        try
        {
            var datos = await _asistenteComercial.ExtraerCotizacionAsync(mensaje, cancellationToken);
            if (!string.IsNullOrWhiteSpace(datos.Cliente))
            {
                var cliente = TerminoExplicito(mensaje, datos.Cliente)
                    ? CoincidenciaUnica(opciones.Clientes, datos.Cliente, x => [x.Nombre, x.CodigoSap])
                    : null;
                if (cliente is null)
                {
                    avisos.Add(_localizer["No se encontró una coincidencia única para «{0}». Selecciónala manualmente.", datos.Cliente].Value);
                }
                else
                {
                    model.ClienteId = cliente.Id;
                }
            }

            if (!string.IsNullOrWhiteSpace(datos.Cultivo))
            {
                var cultivo = TerminoExplicito(mensaje, datos.Cultivo)
                    ? CoincidenciaUnica(opciones.Cultivos, datos.Cultivo, x => [x.Nombre])
                    : null;
                if (cultivo is null)
                {
                    avisos.Add(_localizer["No se encontró una coincidencia única para «{0}». Selecciónala manualmente.", datos.Cultivo].Value);
                }
                else
                {
                    model.CultivoId = cultivo.Id;
                }
            }

            foreach (var linea in datos.Productos!)
            {
                var termino = !string.IsNullOrWhiteSpace(linea.Sku) ? linea.Sku : linea.Descripcion;
                if (string.IsNullOrWhiteSpace(termino))
                {
                    avisos.Add(_localizer["No se pudo identificar un producto. Agrégalo manualmente."].Value);
                    continue;
                }

                var producto = TerminoExplicito(mensaje, termino)
                    ? CoincidenciaUnica(
                        opciones.Productos,
                        termino,
                        x => !string.IsNullOrWhiteSpace(linea.Sku)
                            ? [x.CodigoCatalogo]
                            : [x.Descripcion],
                        soloExacta: !string.IsNullOrWhiteSpace(linea.Sku))
                    : null;
                if (producto is null)
                {
                    avisos.Add(_localizer["No se encontró una coincidencia única para «{0}». Selecciónala manualmente.", termino].Value);
                }
                else if (linea.Cantidad is not > 0 or > 999999999
                    || decimal.Round(linea.Cantidad.Value, 3) != linea.Cantidad.Value)
                {
                    avisos.Add(_localizer["Indica una cantidad válida para «{0}» y agrégalo manualmente.", termino].Value);
                }
                else
                {
                    model.Lineas.Add(new CotizacionLineaFormViewModel
                    {
                        ProductoId = producto.Id,
                        Cantidad = linea.Cantidad.Value
                    });
                }
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or InvalidOperationException
            || ex is TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "No fue posible preparar la cotización a partir del mensaje.");
            avisos.Add(_localizer["No se pudieron interpretar los datos. Completa la cotización manualmente."].Value);
        }

        ViewBag.AvisosBorrador = avisos;
        ViewBag.BorradorInterpretado = true;
        ViewBag.SolicitudOriginal = mensaje.Trim();
        return View("CreateGuided", model);
    }

    private async Task<CotizacionFormViewModel> CrearModeloInicialAsync(CancellationToken cancellationToken)
    {
        var model = new CotizacionFormViewModel();
        try
        {
            var tipoCambio = await _exchangeRateService.GetLatestUsdToMxnAsync(cancellationToken);
            model.TipoCambio = tipoCambio.Rate;
        }
        catch (HttpRequestException ex)
        {
            RegistrarFalloTipoCambio(ex);
        }
        catch (JsonException ex)
        {
            RegistrarFalloTipoCambio(ex);
        }
        catch (TaskCanceledException ex) when (!cancellationToken.IsCancellationRequested)
        {
            RegistrarFalloTipoCambio(ex);
        }

        return model;
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Conversar(string mensaje, CancellationToken cancellationToken)
    {
        return await PrepararAsistida(mensaje, cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(
        CotizacionFormViewModel model,
        CancellationToken cancellationToken,
        bool asistida = false,
        bool vistaPrevia = false,
        bool editarAsistida = false,
        string? revision = null)
    {
        if (asistida)
        {
            ViewData["EditarConversacion"] = true;
        }

        if (asistida && editarAsistida)
        {
            await CargarOpcionesAsync(cancellationToken);
            return View("CreateGuided", model);
        }

        var claimUsuarioId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!int.TryParse(claimUsuarioId, out var usuarioId))
        {
            return Challenge();
        }

        if (model.Lineas.Count == 0)
        {
            ModelState.AddModelError(nameof(model.Lineas), "Agrega al menos un producto.");
        }

        for (var index = 0; index < model.Lineas.Count; index++)
        {
            var linea = model.Lineas[index];
            if (linea.EsTercero)
            {
                var codigo = linea.CodigoCatalogo?.Trim() ?? string.Empty;
                var descripcion = linea.DescripcionProducto?.Trim() ?? string.Empty;
                var unidad = linea.Unidad?.Trim() ?? string.Empty;

                if (codigo.Length == 0
                    || codigo.Length > 50
                    || !Regex.IsMatch(codigo, InputValidationPatterns.CodigoAlfanumerico))
                {
                    ModelState.AddModelError(
                        $"Lineas[{index}].CodigoCatalogo",
                        "El SKU es obligatorio, debe tener máximo 50 caracteres y solo puede incluir letras, números, guion o guion bajo.");
                }

                if (descripcion.Length == 0
                    || descripcion.Length > 500
                    || !Regex.IsMatch(descripcion, InputValidationPatterns.TextoLibre))
                {
                    ModelState.AddModelError(
                        $"Lineas[{index}].DescripcionProducto",
                        "La descripción es obligatoria, debe tener máximo 500 caracteres y no debe incluir caracteres no permitidos.");
                }

                if (unidad.Length == 0
                    || unidad.Length > 20
                    || !Regex.IsMatch(unidad, InputValidationPatterns.TextoLibre))
                {
                    ModelState.AddModelError(
                        $"Lineas[{index}].Unidad",
                        "La unidad es obligatoria, debe tener máximo 20 caracteres y no debe incluir caracteres no permitidos.");
                }

                if (linea.PrecioBase is null
                    || linea.PrecioBase < 0
                    || linea.PrecioBase > 999999999999m)
                {
                    ModelState.AddModelError(
                        $"Lineas[{index}].PrecioBase",
                        "El costo unitario debe ser un valor válido mayor o igual a cero.");
                }
            }
            else if (linea.ProductoId is null or <= 0)
            {
                ModelState.AddModelError(
                    $"Lineas[{index}].ProductoId",
                    "Selecciona un producto del catálogo.");
            }
        }

        if (!ModelState.IsValid)
        {
            await CargarOpcionesAsync(cancellationToken);
            return asistida ? View("CreateGuided", model) : View(model);
        }

        var cliente = await _context.Clientes
            .FirstOrDefaultAsync(x => x.Id == model.ClienteId && x.Activo, cancellationToken);
        if (cliente is null)
        {
            ModelState.AddModelError(nameof(model.ClienteId), "El cliente seleccionado no está disponible.");
            await CargarOpcionesAsync(cancellationToken);
            return asistida ? View("CreateGuided", model) : View(model);
        }

        var usuario = await _context.Usuarios
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == usuarioId && x.Activo, cancellationToken);
        if (usuario is null)
        {
            await HttpContext.SignOutAsync();
            return Challenge();
        }

        var idsProductoCatalogo = model.Lineas
            .Where(x => !x.EsTercero)
            .Select(x => x.ProductoId!.Value)
            .Distinct()
            .ToList();

        var productos = await _context.Productos
            .Include(x => x.Subfamilia)
            .ThenInclude(x => x.Familia)
            .Where(x => idsProductoCatalogo.Contains(x.Id)
                && x.Activo
                && x.Subfamilia.Activa
                && x.Subfamilia.Familia.Activa)
            .ToListAsync(cancellationToken);

        if (productos.Count != idsProductoCatalogo.Count)
        {
            ModelState.AddModelError(nameof(model.Lineas), "Uno o más productos ya no están disponibles.");
            await CargarOpcionesAsync(cancellationToken);
            return asistida ? View("CreateGuided", model) : View(model);
        }

        var cultivo = await _context.Cultivos
            .AsNoTracking()
            .Include(x => x.Grupo)
            .FirstOrDefaultAsync(x => x.Id == model.CultivoId && x.Activo, cancellationToken);
        if (cultivo is null)
        {
            ModelState.AddModelError(nameof(model.CultivoId), "El cultivo seleccionado ya no está disponible.");
            await CargarOpcionesAsync(cancellationToken);
            return asistida ? View("CreateGuided", model) : View(model);
        }

        var productosPorId = productos.ToDictionary(x => x.Id);
        var solicitudes = new List<SolicitudLineaCotizacion>();
        foreach (var linea in model.Lineas)
        {
            if (linea.EsTercero)
            {
                solicitudes.Add(new SolicitudLineaCotizacion
                {
                    CodigoCatalogo = linea.CodigoCatalogo.Trim(),
                    DescripcionProducto = linea.DescripcionProducto.Trim(),
                    Unidad = linea.Unidad.Trim(),
                    PrecioListaUnitario = linea.PrecioBase!.Value,
                    Cantidad = linea.Cantidad,
                    EsProductoTercero = true
                });
            }
            else
            {
                var producto = productosPorId[linea.ProductoId!.Value];
                solicitudes.Add(new SolicitudLineaCotizacion
                {
                    Producto = producto,
                    CodigoCatalogo = producto.CodigoCatalogo,
                    DescripcionProducto = producto.Descripcion,
                    Unidad = producto.Unidad,
                    PrecioListaUnitario = producto.PrecioLista,
                    Cantidad = linea.Cantidad,
                    SemanasEntrega = producto.SemanasEntrega,
                    CantidadMinima = producto.CantidadMinima,
                    CantidadMinimaTexto = producto.CantidadMinimaTexto
                });
            }
        }

        ResultadoCalculoCotizacion calculo;
        try
        {
            calculo = _calculator.Calcular(
                cliente,
                solicitudes,
                model.AplicarIva,
                model.PorcentajeDescuento,
                model.ProyectoGrowSphere);
        }
        catch (ArgumentException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await CargarOpcionesAsync(cancellationToken);
            return asistida ? View("CreateGuided", model) : View(model);
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await CargarOpcionesAsync(cancellationToken);
            return asistida ? View("CreateGuided", model) : View(model);
        }

        if (asistida)
        {
            var huella = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
            {
                UsuarioId = usuarioId,
                Formulario = model,
                Cliente = new { cliente.Id, cliente.Nombre, cliente.CodigoSap, cliente.ClaveImportacion,
                    cliente.Direccion, cliente.Zona, cliente.FactorGeneral, cliente.FactorStreamline },
                Cultivo = new { cultivo.Id, cultivo.Nombre, Grupo = cultivo.Grupo.Nombre },
                calculo.Subtotal,
                calculo.MontoDescuento,
                calculo.MontoIva,
                calculo.Total,
                calculo.Avisos,
                Lineas = calculo.Lineas.Select(x => new
                {
                    ProductoId = x.Producto?.Id,
                    x.CodigoCatalogo,
                    x.DescripcionProducto,
                    x.Unidad,
                    x.Cantidad,
                    x.PrecioListaUnitario,
                    x.FactorAplicado,
                    x.PorcentajeDescuento,
                    x.ImporteNeto,
                    Familia = x.Producto?.Subfamilia.Familia.Nombre,
                    Clasificacion = x.Producto?.Clasificacion,
                    CantidadMinima = x.Producto?.CantidadMinima,
                    CantidadMinimaTexto = x.Producto?.CantidadMinimaTexto
                }).ToArray()
            })));

            var revisionValida = false;
            if (!vistaPrevia && !string.IsNullOrEmpty(revision))
            {
                try
                {
                    revisionValida = _previewProtector.Unprotect(revision) == huella;
                }
                catch (CryptographicException ex)
                {
                    _logger.LogWarning(ex, "La previsualización de cotización expiró o no es válida.");
                }
            }

            if (!revisionValida)
            {
                return View("PreviewGuided", new CotizacionAsistidaPreview
                {
                    Formulario = model,
                    Calculo = calculo,
                    Cliente = cliente.Nombre,
                    Cultivo = cultivo.Nombre,
                    Revision = _previewProtector.Protect(huella, TimeSpan.FromMinutes(15)),
                    Aviso = vistaPrevia ? null : "Los datos cambiaron o la previsualización expiró. Revísala y confirma nuevamente."
                });
            }
        }

        var cotizacion = new Cotizacion
        {
            Folio = $"COT-{DateTime.UtcNow:yyyyMMdd}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(4))}",
            ClienteId = cliente.Id,
            UsuarioId = usuario.Id,
            FechaCotizacion = DateTime.SpecifyKind(model.FechaCotizacion.Date, DateTimeKind.Unspecified),
            NombreCliente = cliente.Nombre,
            CodigoSapCliente = cliente.CodigoSap,
            ReferenciaCliente = cliente.ClaveImportacion,
            DireccionCliente = cliente.Direccion,
            Zona = cliente.Zona,
            NombreVendedor = string.Join(
                " ",
                new[] { usuario.Nombre, usuario.ApellidoPaterno, usuario.ApellidoMaterno }
                    .Where(nombre => !string.IsNullOrWhiteSpace(nombre))),
            FechaCreacion = DateTime.UtcNow,
            FechaVigencia = model.FechaVigencia.HasValue
                ? DateTime.SpecifyKind(model.FechaVigencia.Value.Date, DateTimeKind.Local).ToUniversalTime()
                : null,
            Moneda = "USD",
            TipoCambio = model.TipoCambio,
            Cultivo = cultivo.Nombre,
            CropGroup = cultivo.Grupo.Nombre,
            PorcentajeDescuento = calculo.PorcentajeDescuento,
            PorcentajeIva = calculo.PorcentajeIva,
            Subtotal = calculo.Subtotal,
            MontoDescuento = calculo.MontoDescuento,
            MontoIva = calculo.MontoIva,
            Total = calculo.Total,
            Observaciones = model.Observaciones?.Trim()
        };

        foreach (var linea in calculo.Lineas)
        {
            cotizacion.Detalles.Add(new CotizacionDetalle
            {
                ProductoId = linea.Producto?.Id,
                EsProductoTercero = linea.EsProductoTercero,
                CodigoCatalogo = linea.CodigoCatalogo,
                DescripcionProducto = linea.DescripcionProducto,
                FamiliaProducto = linea.Producto?.Subfamilia.Familia.Nombre
                    ?? (linea.EsProductoTercero ? "Producto de terceros" : null),
                Clasificacion = linea.Producto?.Clasificacion
                    ?? (linea.EsProductoTercero ? "Producto de terceros" : null),
                Unidad = linea.Unidad,
                CantidadMinimaTexto = linea.Producto?.CantidadMinimaTexto
                    ?? linea.Producto?.CantidadMinima?.ToString("N3"),
                Cantidad = linea.Cantidad,
                PrecioListaUnitario = linea.PrecioListaUnitario,
                FactorAplicado = linea.FactorAplicado,
                PorcentajeDescuento = linea.PorcentajeDescuento,
                PrecioNetoUnitario = linea.PrecioNetoUnitario
                    * (1m - linea.PorcentajeDescuento / 100m),
                ImporteNeto = linea.ImporteNeto
            });
        }

        _context.Cotizaciones.Add(cotizacion);
        await _context.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Cotización creada correctamente.";
        TempData["QuoteWarnings"] = JsonSerializer.Serialize(calculo.Avisos);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Analizar(
        [FromBody] QuotationAnalysisRequest request,
        CancellationToken cancellationToken)
    {
        return AnalizarCotizacion(request, cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ActionName("Analyze")]
    public Task<IActionResult> Analyze(
        [FromBody] QuotationAnalysisRequest request,
        CancellationToken cancellationToken)
    {
        return AnalizarCotizacion(request, cancellationToken);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChatearCotizacion(
        [FromBody] QuotationChatRequest request,
        CancellationToken cancellationToken)
    {
        if (request.CotizacionId <= 0)
        {
            return BadRequest("Cotización no válida.");
        }

        var message = request.Message?.Trim() ?? string.Empty;
        if (message.Length == 0)
        {
            return BadRequest("Captura una pregunta para el asistente.");
        }
        if (message.Length > 2000)
        {
            return BadRequest("La pregunta no puede superar 2000 caracteres.");
        }

        var cotizacion = await _context.Cotizaciones
            .AsNoTracking()
            .Include(x => x.Cliente)
            .Include(x => x.Detalles)
            .FirstOrDefaultAsync(x => x.Id == request.CotizacionId, cancellationToken);
        if (cotizacion is null)
        {
            return NotFound();
        }

        if (!PuedeVerTodasLasCotizaciones()
            && cotizacion.UsuarioId != ObtenerUsuarioIdActual())
        {
            return Forbid();
        }

        var context = new QuotationAnalysisRequest
        {
            CotizacionId = cotizacion.Id,
            Cliente = cotizacion.NombreCliente,
            Zona = cotizacion.Zona ?? cotizacion.Cliente.Zona,
            Cultivo = cotizacion.Cultivo,
            Moneda = cotizacion.Moneda,
            Observaciones = cotizacion.Observaciones,
            Lineas = cotizacion.Detalles
                .Select(x => new QuotationAnalysisLine
                {
                    ProductoId = x.ProductoId,
                    Codigo = x.CodigoCatalogo,
                    Descripcion = x.DescripcionProducto,
                    Unidad = x.Unidad,
                    Cantidad = x.Cantidad,
                    PrecioNetoUnitario = x.PrecioNetoUnitario
                })
                .ToArray()
        };

        try
        {
            var answer = await _quotationChatAssistant.ChatAsync(
                request,
                context,
                cancellationToken);
            await RegistrarAnalisisAsync(cotizacion.Id, cancellationToken);
            return Json(new QuotationChatResult { Respuesta = answer });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(
                ex,
                "El asistente local de cotización no respondió para la cotización {CotizacionId}.",
                cotizacion.Id);
            return StatusCode(
                503,
                "Asistente Virtual no disponible por el momento");
        }
    }

    private async Task<IActionResult> AnalizarCotizacion(
        QuotationAnalysisRequest request,
        CancellationToken cancellationToken)
    {
        if (request.CotizacionId.HasValue)
        {
            var cotizacion = await _context.Cotizaciones
                .AsNoTracking()
                .Include(x => x.Cliente)
                .Include(x => x.Detalles)
                .FirstOrDefaultAsync(x => x.Id == request.CotizacionId.Value, cancellationToken);
            if (cotizacion is null)
            {
                return NotFound();
            }

            var puedeVer = PuedeVerTodasLasCotizaciones()
                || cotizacion.UsuarioId == ObtenerUsuarioIdActual();
            if (!puedeVer)
            {
                return Forbid();
            }

            request.Cliente = cotizacion.NombreCliente;
            request.Zona = cotizacion.Zona ?? cotizacion.Cliente.Zona;
            request.Moneda = cotizacion.Moneda;
            request.Cultivo = cotizacion.Cultivo;
            request.Observaciones = cotizacion.Observaciones;
            request.Lineas = cotizacion.Detalles
                .Select(x => new QuotationAnalysisLine
                {
                    ProductoId = x.ProductoId,
                    Codigo = x.CodigoCatalogo,
                    Descripcion = x.DescripcionProducto,
                    Unidad = x.Unidad,
                    Cantidad = x.Cantidad
                })
                .ToArray();
        }
        else if (request.ClienteId.HasValue)
        {
            var cliente = await _context.Clientes
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.Id == request.ClienteId.Value && x.Activo,
                    cancellationToken);
            if (cliente is not null)
            {
                request.Cliente = cliente.Nombre;
                request.Zona = cliente.Zona;
            }
        }

        try
        {
            var resultado = await _quotationAssistant.AnalyzeAsync(request, cancellationToken);
            await RegistrarAnalisisAsync(request.CotizacionId, cancellationToken);
            return Json(resultado);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "No fue posible generar el análisis inteligente de la cotización.");
            return StatusCode(
                503,
                "El asistente inteligente no está disponible en este momento. Puedes continuar con el guardado normal de la cotización.");
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarObservaciones(
        int id,
        string? observaciones,
        CancellationToken cancellationToken)
    {
        var usuarioId = ObtenerUsuarioIdActual();
        if (!usuarioId.HasValue)
        {
            return Challenge();
        }

        var cotizacion = await _context.Cotizaciones
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (cotizacion is null)
        {
            return NotFound();
        }
        if (!PuedeVerTodasLasCotizaciones() && cotizacion.UsuarioId != usuarioId)
        {
            return Forbid();
        }

        cotizacion.Observaciones = observaciones?.Trim();
        await _context.SaveChangesAsync(cancellationToken);
        TempData["SuccessMessage"] = "Observaciones comerciales guardadas correctamente.";
        return RedirectToAction(nameof(Details), new { id });
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var usuarioId))
        {
            return Challenge();
        }

        var consulta = _context.Cotizaciones
            .AsNoTracking()
            .Include(x => x.Detalles)
            .Include(x => x.Usuario)
            .Include(x => x.Cliente)
            .AsQueryable();
        if (!PuedeVerTodasLasCotizaciones())
        {
            consulta = consulta.Where(x => x.UsuarioId == usuarioId);
        }

        var cotizacion = await consulta.FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (cotizacion is null)
        {
            return NotFound();
        }

        if (TempData["QuoteWarnings"] is string avisosJson)
        {
            ViewBag.Avisos = JsonSerializer.Deserialize<List<string>>(avisosJson) ?? new List<string>();
        }

        return View(cotizacion);
    }

    private async Task<(List<Cliente> Clientes, List<Producto> Productos, List<Cultivo> Cultivos)> CargarOpcionesAsync(
        CancellationToken cancellationToken)
    {
        var clientes = await _context.Clientes
            .AsNoTracking()
            .Where(x => x.Activo)
            .OrderBy(x => x.Nombre)
            .ToListAsync(cancellationToken);

        var productos = await _context.Productos
            .AsNoTracking()
            .Include(x => x.Subfamilia)
            .ThenInclude(x => x.Familia)
            .Where(x => x.Activo && x.Subfamilia.Activa && x.Subfamilia.Familia.Activa)
            .OrderBy(x => x.CodigoCatalogo)
            .ToListAsync(cancellationToken);

        var cultivos = await _context.Cultivos
            .AsNoTracking()
            .Include(x => x.Grupo)
            .Where(x => x.Activo)
            .OrderBy(x => x.Nombre)
            .ThenBy(x => x.Grupo.Nombre)
            .ToListAsync(cancellationToken);
        ViewBag.Clientes = clientes;
        ViewBag.Productos = productos;
        ViewBag.Cultivos = cultivos;
        return (clientes, productos, cultivos);
    }

    private static bool TerminoExplicito(string mensaje, string termino) =>
        termino.Trim().Length is > 0 and <= 100
        && mensaje.Contains(termino.Trim(), StringComparison.OrdinalIgnoreCase);

    private static T? CoincidenciaUnica<T>(
        IEnumerable<T> elementos,
        string termino,
        Func<T, IEnumerable<string?>> nombres,
        bool soloExacta = false) where T : class
    {
        var valor = termino.Trim();
        var exactos = elementos.Where(x => nombres(x).Any(nombre =>
            string.Equals(nombre?.Trim(), valor, StringComparison.OrdinalIgnoreCase))).Take(2).ToList();
        if (exactos.Count > 0)
        {
            return exactos.Count == 1 ? exactos[0] : null;
        }

        if (soloExacta)
        {
            return null;
        }

        var parciales = elementos.Where(x => nombres(x).Any(nombre =>
            nombre?.Contains(valor, StringComparison.OrdinalIgnoreCase) == true)).Take(2).ToList();
        return parciales.Count == 1 ? parciales[0] : null;
    }

    private void RegistrarFalloTipoCambio(Exception exception)
    {
        _logger.LogWarning(exception, "No fue posible consultar el tipo de cambio USD/MXN.");
        ViewBag.TipoCambioWarning =
            "No se pudo consultar el tipo de cambio automáticamente. Captúralo manualmente para continuar.";
    }

    private int? ObtenerUsuarioIdActual()
    {
        return int.TryParse(
            User.FindFirstValue(ClaimTypes.NameIdentifier),
            out var usuarioId)
            ? usuarioId
            : null;
    }

    private async Task RegistrarAnalisisAsync(
        int? cotizacionId,
        CancellationToken cancellationToken)
    {
        var usuario = User.Identity?.IsAuthenticated == true
            ? User.Identity.Name ?? "Desconocido"
            : "Desconocido";

        _context.Auditorias.Add(new Auditoria
        {
            Usuario = usuario,
            Accion = "Analizar",
            Entidad = "Cotizacion",
            EntidadId = cotizacionId?.ToString() ?? "Nueva",
            Detalles = "Análisis inteligente de cotización generado",
            DireccionIp = HttpContext.Connection.RemoteIpAddress?.ToString()
        });
        await _context.SaveChangesAsync(cancellationToken);
    }

    private IQueryable<Cotizacion> CrearConsultaCotizaciones(int usuarioId)
    {
        var consulta = _context.Cotizaciones
            .AsNoTracking()
            .AsQueryable();
        return PuedeVerTodasLasCotizaciones()
            ? consulta
            : consulta.Where(x => x.UsuarioId == usuarioId);
    }

    private async Task<IReadOnlyList<UsuarioCotizacionFiltroViewModel>> ObtenerUsuariosFiltroAsync(
        CancellationToken cancellationToken)
    {
        var datosUsuarios = await _context.Usuarios
            .AsNoTracking()
            .Select(x => new
            {
                x.Id,
                x.Nombre,
                x.ApellidoPaterno,
                x.ApellidoMaterno,
                x.Email
            })
            .ToListAsync(cancellationToken);

        return datosUsuarios
            .Select(x => new UsuarioCotizacionFiltroViewModel
            {
                Id = x.Id,
                NombreCompleto = string.Join(
                    " ",
                    new[] { x.Nombre, x.ApellidoPaterno, x.ApellidoMaterno }
                        .Where(nombre => !string.IsNullOrWhiteSpace(nombre))),
                Email = x.Email
            })
            .OrderBy(x => x.NombreCompleto)
            .ToArray();
    }

    private static IQueryable<Cotizacion> FiltrarPorUsuario(
        IQueryable<Cotizacion> consulta,
        IReadOnlyList<UsuarioCotizacionFiltroViewModel> usuarios,
        string busqueda,
        out int usuariosCoincidentes)
    {
        var idsUsuariosCoincidentes = usuarios
            .Where(x =>
                x.NombreCompleto.Contains(busqueda, StringComparison.OrdinalIgnoreCase)
                || x.Email.Contains(busqueda, StringComparison.OrdinalIgnoreCase))
            .Select(x => x.Id)
            .ToArray();

        usuariosCoincidentes = idsUsuariosCoincidentes.Length;
        return idsUsuariosCoincidentes.Length == 0
            ? consulta.Where(_ => false)
            : consulta.Where(x =>
                x.UsuarioId.HasValue
                && idsUsuariosCoincidentes.Contains(x.UsuarioId.Value));
    }

    private static IQueryable<Cotizacion> AplicarFiltrosCotizacion(
        IQueryable<Cotizacion> consulta,
        string? zona,
        DateTime? fechaDesde,
        DateTime? fechaHasta)
    {
        if (!string.IsNullOrWhiteSpace(zona))
        {
            consulta = consulta.Where(x => (x.Zona ?? x.Cliente.Zona) == zona);
        }

        if (fechaDesde.HasValue)
        {
            var fechaInicial = fechaDesde.Value.Date;
            consulta = consulta.Where(x => x.FechaCotizacion >= fechaInicial);
        }

        if (fechaHasta.HasValue)
        {
            var fechaFinal = fechaHasta.Value.Date;
            consulta = consulta.Where(x => x.FechaCotizacion <= fechaFinal);
        }

        return consulta;
    }

    private static IQueryable<CotizacionLineaListadoViewModel> ProyectarLineas(
        IQueryable<Cotizacion> consulta)
    {
        return consulta
            .SelectMany(cotizacion => cotizacion.Detalles.Select(detalle =>
                new CotizacionLineaListadoViewModel
                {
                    Folio = cotizacion.Folio,
                    Zona = cotizacion.Zona ?? cotizacion.Cliente.Zona ?? "—",
                    Cliente = cotizacion.NombreCliente,
                    Vendedor = cotizacion.NombreVendedor,
                    Fecha = cotizacion.FechaCotizacion,
                    Cultivo = cotizacion.Cultivo ?? "—",
                    GrupoCultivo = cotizacion.CropGroup ?? "—",
                    FamiliaProducto = detalle.FamiliaProducto ?? "—",
                    Sku = detalle.CodigoCatalogo,
                    Descripcion = detalle.DescripcionProducto,
                    Cantidad = detalle.Cantidad,
                    PrecioUnitario = detalle.PrecioListaUnitario,
                    Descuento = detalle.PorcentajeDescuento,
                    Total = detalle.ImporteNeto,
                    CotizacionId = cotizacion.Id,
                    FechaCreacion = cotizacion.FechaCreacion,
                    DetalleId = detalle.Id
                }))
            .OrderByDescending(x => x.FechaCreacion)
            .ThenBy(x => x.DetalleId);
    }

    private static IQueryable<CotizacionLineaListadoViewModel> AplicarFiltrosLinea(
        IQueryable<CotizacionLineaListadoViewModel> consulta,
        string? sku,
        string? cultivo,
        string? cliente)
    {
        if (!string.IsNullOrWhiteSpace(sku))
        {
            var skuNormalizado = sku.ToLowerInvariant();
            consulta = consulta.Where(x => x.Sku.ToLower().Contains(skuNormalizado));
        }

        if (!string.IsNullOrWhiteSpace(cultivo))
        {
            consulta = consulta.Where(x => x.Cultivo == cultivo);
        }

        if (!string.IsNullOrWhiteSpace(cliente))
        {
            consulta = consulta.Where(x => x.Cliente == cliente);
        }

        return consulta;
    }

    private bool PuedeVerTodasLasCotizaciones()
    {
        return User.IsInRole("Administrador")
            || User.IsInRole("Customer Services")
            || User.IsInRole("Ejecutivo Comercial")
            || User.IsInRole("Gerente comercial");
    }
}
