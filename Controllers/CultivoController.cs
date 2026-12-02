using CotizadorIA.Data;
using CotizadorIA.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace CotizadorIA.Controllers;

[Authorize(Roles = "Administrador,Analista de Precios")]
public class CultivoController : Controller
{
    private readonly ApplicationDbContext _context;

    public CultivoController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var cultivos = await _context.Cultivos
            .AsNoTracking()
            .Include(x => x.Grupo)
            .OrderBy(x => x.Nombre)
            .ThenBy(x => x.Grupo.Nombre)
            .ToListAsync(cancellationToken);
        return View(cultivos);
    }

    [HttpGet]
    public IActionResult Create()
    {
        return View("Form", new CultivoFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CultivoFormViewModel model, CancellationToken cancellationToken)
    {
        Normalizar(model);
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var grupo = await BuscarGrupoAsync(model.Grupo, cancellationToken);
        if (grupo is not null && await ExisteCultivoAsync(model.Nombre, grupo.Id, null, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.Nombre), "Ese cultivo ya existe en el grupo seleccionado.");
            return View("Form", model);
        }

        var cultivo = new Cultivo
        {
            Nombre = model.Nombre,
            Grupo = grupo ?? new GrupoCultivo { Nombre = model.Grupo }
        };
        _context.Cultivos.Add(cultivo);

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (EsViolacionUnica(ex))
        {
            ModelState.AddModelError(nameof(model.Nombre), "El cultivo o el grupo ya existe.");
            return View("Form", model);
        }

        TempData["SuccessMessage"] = "Cultivo creado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var cultivo = await _context.Cultivos
            .AsNoTracking()
            .Include(x => x.Grupo)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (cultivo is null)
        {
            return NotFound();
        }

        return View("Form", new CultivoFormViewModel
        {
            Id = cultivo.Id,
            Nombre = cultivo.Nombre,
            Grupo = cultivo.Grupo.Nombre,
            Activo = cultivo.Activo
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(
        int id,
        CultivoFormViewModel model,
        CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        Normalizar(model);
        if (!ModelState.IsValid)
        {
            return View("Form", model);
        }

        var cultivo = await _context.Cultivos
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (cultivo is null)
        {
            return NotFound();
        }

        var grupo = await BuscarGrupoAsync(model.Grupo, cancellationToken);
        if (grupo is not null && await ExisteCultivoAsync(model.Nombre, grupo.Id, id, cancellationToken))
        {
            ModelState.AddModelError(nameof(model.Nombre), "Ese cultivo ya existe en el grupo seleccionado.");
            return View("Form", model);
        }

        cultivo.Nombre = model.Nombre;
        cultivo.Grupo = grupo ?? new GrupoCultivo { Nombre = model.Grupo };
        cultivo.Activo = model.Activo;

        try
        {
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (EsViolacionUnica(ex))
        {
            ModelState.AddModelError(nameof(model.Nombre), "El cultivo o el grupo ya existe.");
            return View("Form", model);
        }

        TempData["SuccessMessage"] = "Cultivo actualizado correctamente.";
        return RedirectToAction(nameof(Index));
    }

    private Task<GrupoCultivo?> BuscarGrupoAsync(string nombre, CancellationToken cancellationToken)
    {
        var nombreNormalizado = nombre.ToUpper();
        return _context.GruposCultivo
            .FirstOrDefaultAsync(x => x.Nombre.ToUpper() == nombreNormalizado, cancellationToken);
    }

    private Task<bool> ExisteCultivoAsync(
        string nombre,
        int grupoId,
        int? excluirId,
        CancellationToken cancellationToken)
    {
        var nombreNormalizado = nombre.ToUpper();
        var cultivos = _context.Cultivos.Where(
            x => x.GrupoCultivoId == grupoId && x.Nombre.ToUpper() == nombreNormalizado);
        if (excluirId.HasValue)
        {
            cultivos = cultivos.Where(x => x.Id != excluirId.Value);
        }

        return cultivos.AnyAsync(cancellationToken);
    }

    private static bool EsViolacionUnica(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException
        {
            SqlState: PostgresErrorCodes.UniqueViolation
        };
    }

    private static void Normalizar(CultivoFormViewModel model)
    {
        model.Nombre = model.Nombre?.Trim() ?? string.Empty;
        model.Grupo = model.Grupo?.Trim() ?? string.Empty;
    }
}
