using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

using CotizadorIA.Data;
using CotizadorIA.Models;
using Microsoft.AspNetCore.Authorization;
using CotizadorIA;
using Microsoft.Extensions.Localization;

namespace CotizadorIA.Controllers;

[Authorize(Roles = "Administrador")]
public class UsuarioController : Controller
{
    private readonly UsuarioData _usuarioData;
    private readonly RolData _rolData;
    private readonly IStringLocalizer<SharedResource> _localizer;

    public UsuarioController(
        RolData rolData,
        UsuarioData usuarioData,
        IStringLocalizer<SharedResource> localizer)
    {
        _rolData = rolData;
        _usuarioData = usuarioData;
        _localizer = localizer;
    }

    private async Task CargarRoles(int? rolSeleccionado = null)
    {
        var roles = await _rolData.ObtenerRoles();
        var rolesDisponibles = roles.Where(x => x.Activo || x.Id == rolSeleccionado);
        ViewBag.Roles = rolesDisponibles
            .Select(role => new SelectListItem
            {
                Text = _localizer[role.Nombre],
                Value = role.Id.ToString(),
                Selected = role.Id == rolSeleccionado
            })
            .ToList();
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var usuarios = await _usuarioData.ObtenerUsuarios(cancellationToken);
        var modelo = usuarios.Select(usuario => new UsuarioListaViewModel
        {
            Id = usuario.Id,
            NombreCompleto = string.Join(
                " ",
                new[] { usuario.Nombre, usuario.ApellidoPaterno, usuario.ApellidoMaterno }
                    .Where(x => !string.IsNullOrWhiteSpace(x))),
            Email = usuario.Email,
            Rol = usuario.Rol.Nombre,
            Activo = usuario.Activo,
            IntentosFallidos = usuario.IntentosFallidos,
            BloqueadoHasta = usuario.BloqueadoHasta,
            FechaCreacion = usuario.FechaCreacion,
            FechaModificacion = usuario.FechaModificacion
        }).ToList();

        return View(modelo);
    }

    // GET: Usuario/Create
    public async Task<IActionResult> CreateUser()
    {
        await CargarRoles();

        return View(new CreateUsuarioViewModel());
    }

    // POST: Usuario/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateUser(CreateUsuarioViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await CargarRoles();
            return View(model);
        }

        try
        {
            await _usuarioData.CreateUsuario(model);
            TempData["SuccessMessage"] = "Usuario creado exitosamente.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await CargarRoles();
            return View(model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var usuario = await _usuarioData.ObtenerUsuario(id, cancellationToken);
        if (usuario is null)
        {
            return NotFound();
        }

        await CargarRoles(usuario.RolId);
        return View(new EditUsuarioViewModel
        {
            Id = usuario.Id,
            Nombre = usuario.Nombre,
            ApellidoPaterno = usuario.ApellidoPaterno,
            ApellidoMaterno = usuario.ApellidoMaterno,
            Email = usuario.Email,
            RolId = usuario.RolId,
            Activo = usuario.Activo
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, EditUsuarioViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await CargarRoles(model.RolId);
            return View(model);
        }

        try
        {
            var actualizado = await _usuarioData.ActualizarUsuario(id, model, cancellationToken);
            if (actualizado is null)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] = "Usuario actualizado correctamente.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            await CargarRoles(model.RolId);
            return View(model);
        }
    }

}