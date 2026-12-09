using CotizadorIA.Models;
using CotizadorIA.Filters;
using CotizadorIA.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CotizadorIA.Controllers;

[Authorize(Roles = "Administrador")]
public class ImportacionController : Controller
{
    private readonly ExcelImportService _importador;
    private readonly ILogger<ImportacionController> _logger;

    public ImportacionController(ExcelImportService importador, ILogger<ImportacionController> logger)
    {
        _importador = importador;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> Historial(CancellationToken cancellationToken)
    {
        return View(await _importador.ObtenerHistorialAsync(UsuarioActual, cancellationToken));
    }

    [HttpGet]
    public IActionResult Cargar(string entidad)
    {
        if (!EsEntidadValida(entidad))
        {
            return BadRequest();
        }

        return View(new ImportacionCargaViewModel { Entidad = entidad });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ContinueNavigation]
    public async Task<IActionResult> Cargar(
        ImportacionCargaViewModel model,
        CancellationToken cancellationToken)
    {
        if (!EsEntidadValida(model.Entidad))
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            var carga = await _importador.CrearCargaAsync(model.Archivo!, model.Entidad, UsuarioActual, cancellationToken);
            return RedirectToAction(nameof(Mapear), new { id = carga.Id });
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError(nameof(model.Archivo), ex.Message);
        }
        catch (IOException ex)
        {
            _logger.LogWarning(ex, "No se pudo leer el archivo de importación.");
            ModelState.AddModelError(
                nameof(model.Archivo),
                "No se pudo leer el archivo. Verifica que sea un archivo Excel válido.");
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "El archivo de importación no es válido.");
            ModelState.AddModelError(
                nameof(model.Archivo),
                "El archivo Excel no es válido. Verifica el formato y vuelve a intentarlo.");
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Mapear(int id, int? perfilId, CancellationToken cancellationToken)
    {
        var model = await _importador.ObtenerMapeoAsync(id, UsuarioActual, perfilId, cancellationToken);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ContinueNavigation]
    public IActionResult AplicarPerfil(int id, int perfilId)
    {
        return RedirectToAction(nameof(Mapear), new { id, perfilId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ContinueNavigation]
    public async Task<IActionResult> Mapear(
        int id,
        ImportacionMapeoViewModel model,
        CancellationToken cancellationToken)
    {
        try
        {
            var guardado = await _importador.GuardarMapeoAsync(
                id,
                UsuarioActual,
                model.Columnas,
                model.NombrePerfil,
                cancellationToken);
            if (!guardado)
            {
                return NotFound();
            }

            return RedirectToAction(nameof(Preview), new { id });
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            var original = await _importador.ObtenerMapeoAsync(id, UsuarioActual, null, cancellationToken);
            if (original is null)
            {
                return NotFound();
            }

            original.Columnas = model.Columnas;
            original.NombrePerfil = model.NombrePerfil;
            return View(original);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Preview(int id, CancellationToken cancellationToken)
    {
        try
        {
            var resumen = await _importador.ObtenerResumenAsync(id, UsuarioActual, cancellationToken);
            return resumen is null ? NotFound() : View(resumen);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "No fue posible cargar la vista previa de la importación {ImportacionId}.",
                id);
            TempData["ErrorMessage"] =
                "No fue posible cargar los datos de esta importación. Puedes volver al historial e intentar nuevamente.";
            return RedirectToAction(nameof(Historial));
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ContinueNavigation]
    public async Task<IActionResult> Procesar(int id, CancellationToken cancellationToken)
    {
        try
        {
            var resumen = await _importador.ProcesarAsync(id, UsuarioActual, cancellationToken);
            if (resumen is null)
            {
                return NotFound();
            }
            if (resumen.Errores > 0)
            {
                TempData["ErrorMessage"] =
                    "No se guardaron cambios: existen filas con errores. Corrige todas las importaciones pendientes antes de continuar.";
            }
            else
            {
                TempData["SuccessMessage"] =
                    "Los registros válidos se guardaron correctamente.";
            }
            return RedirectToAction(nameof(Preview), new { id });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "No fue posible procesar la importación {ImportacionId}.",
                id);
            TempData["ErrorMessage"] =
                "No fue posible procesar la importación. Los registros quedaron pendientes y puedes volver a intentar o corregirlos.";
            return RedirectToAction(nameof(Preview), new { id });
        }
    }

    [HttpGet]
    public async Task<IActionResult> VerFila(int id, int filaId, CancellationToken cancellationToken)
    {
        try
        {
            var model = await _importador.ObtenerCorreccionAsync(id, filaId, UsuarioActual, cancellationToken);
            if (model is null)
            {
                TempData["ErrorMessage"] =
                    "La importación o la fila ya no están disponibles.";
                return RedirectToAction(nameof(Preview), new { id });
            }

            model.SoloLectura = true;
            return View("Corregir", model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "No fue posible abrir la fila {FilaId} de la importación {ImportacionId}.",
                filaId,
                id);
            TempData["ErrorMessage"] =
                "No fue posible cargar los detalles de la fila. Puedes volver a la lista de errores.";
            return RedirectToAction(nameof(Preview), new { id });
        }
    }

    [HttpGet]
    public async Task<IActionResult> Corregir(int id, int filaId, CancellationToken cancellationToken)
    {
        try
        {
            var model = await _importador.ObtenerCorreccionAsync(id, filaId, UsuarioActual, cancellationToken);
            if (model is null)
            {
                TempData["ErrorMessage"] =
                    "La importación o la fila ya no están disponibles.";
                return RedirectToAction(nameof(Preview), new { id });
            }

            return View(model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "No fue posible abrir la corrección de la fila {FilaId} de la importación {ImportacionId}.",
                filaId,
                id);
            TempData["ErrorMessage"] =
                "No fue posible cargar la fila. Puedes volver a la lista de errores.";
            return RedirectToAction(nameof(Preview), new { id });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [ContinueNavigation]
    public async Task<IActionResult> Corregir(
        int id,
        int filaId,
        ImportacionCorreccionViewModel model,
        CancellationToken cancellationToken)
    {
        try
        {
            var guardado = await _importador.GuardarCorreccionAsync(
                id,
                filaId,
                UsuarioActual,
                model.Datos,
                cancellationToken);
            if (!guardado)
            {
                return NotFound();
            }

            var resumen = await _importador.ObtenerResumenAsync(
                id,
                UsuarioActual,
                cancellationToken);
            var filaActualizada = resumen?.Filas.SingleOrDefault(x => x.Id == filaId);
            if (filaActualizada?.Estado == "Error")
            {
                TempData["ErrorMessage"] =
                    "La fila sigue con errores. Corrígelos antes de continuar con el procesamiento.";
            }
            else
            {
                TempData["SuccessMessage"] =
                    "La corrección quedó guardada y la fila ya está lista.";
            }
            return RedirectToAction(nameof(Preview), new { id });
        }
        catch (InvalidDataException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            try
            {
                var original = await _importador.ObtenerCorreccionAsync(id, filaId, UsuarioActual, cancellationToken);
                if (original is null)
                {
                    TempData["ErrorMessage"] =
                        "La fila ya no está disponible.";
                    return RedirectToAction(nameof(Preview), new { id });
                }

                original.Datos = model.Datos;
                return View(original);
            }
            catch (Exception loadException)
            {
                _logger.LogError(loadException,
                    "No fue posible recargar la corrección de la fila {FilaId}.",
                    filaId);
                TempData["ErrorMessage"] =
                    "No fue posible recargar la corrección. Vuelve a la lista de errores.";
                return RedirectToAction(nameof(Preview), new { id });
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex,
                "No fue posible guardar la corrección de la importación {ImportacionId}, fila {FilaId}.",
                id,
                filaId);
            ModelState.AddModelError(
                string.Empty,
                "No fue posible guardar la corrección. Verifica los datos e intenta nuevamente.");
            try
            {
                var original = await _importador.ObtenerCorreccionAsync(
                    id,
                    filaId,
                    UsuarioActual,
                    cancellationToken);
                if (original is null)
                {
                    TempData["ErrorMessage"] =
                        "La fila ya no está disponible.";
                    return RedirectToAction(nameof(Preview), new { id });
                }

                original.Datos = model.Datos;
                return View(original);
            }
            catch (Exception loadException)
            {
                _logger.LogError(loadException,
                    "No fue posible recargar la corrección de la fila {FilaId}.",
                    filaId);
                TempData["ErrorMessage"] =
                    "No fue posible recargar la corrección. Vuelve a la lista de errores.";
                return RedirectToAction(nameof(Preview), new { id });
            }
        }
    }

    private string UsuarioActual => User.Identity?.Name ?? string.Empty;

    private static bool EsEntidadValida(string? entidad)
    {
        return entidad is "Cliente" or "Producto";
    }
}
