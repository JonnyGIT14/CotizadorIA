using CotizadorIA.Data;
using CotizadorIA.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CotizadorIA.Controllers;

[Authorize(Roles = "Administrador")]
public class ClienteController : Controller
{
    private readonly ClienteData _clienteData;

    public ClienteController(ClienteData clienteData)
    {
        _clienteData = clienteData;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var clientes = await _clienteData.ObtenerClientesAsync(incluirInactivos: true, cancellationToken);
        return View(clientes);
    }

    [HttpGet]
    public IActionResult Create()
    {
        CargarZonas();
        return View("Form", new ClienteFormViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ClienteFormViewModel model, CancellationToken cancellationToken)
    {
        ValidarZona(model);
        if (!ModelState.IsValid)
        {
            CargarZonas();
            return View("Form", model);
        }

        try
        {
            await _clienteData.CrearClienteAsync(Mapear(model), cancellationToken);
            TempData["SuccessMessage"] = "Cliente creado correctamente.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.CodigoSap), ex.Message);
            CargarZonas();
            return View("Form", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var cliente = await _clienteData.ObtenerClienteAsync(id, cancellationToken);
        CargarZonas();
        return cliente is null ? NotFound() : View("Form", Mapear(cliente));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ClienteFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        ValidarZona(model);
        if (!ModelState.IsValid)
        {
            CargarZonas();
            return View("Form", model);
        }

        try
        {
            var actualizado = await _clienteData.ActualizarClienteAsync(id, Mapear(model), cancellationToken);
            if (actualizado is null)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] = "Cliente actualizado correctamente.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.CodigoSap), ex.Message);
            CargarZonas();
            return View("Form", model);
        }
    }

    private static Cliente Mapear(ClienteFormViewModel model)
    {
        return new Cliente
        {
            Id = model.Id,
            Nombre = model.Nombre,
            Zona = model.Zona,
            Categoria = model.Categoria,
            CodigoSap = model.CodigoSap,
            FactorGeneral = model.FactorGeneral,
            FactorStreamline = model.FactorStreamline,
            Direccion = model.Direccion,
            Email = model.Email,
            Telefono = model.Telefono,
            Apellido = model.Apellido,
            Activo = model.Activo
        };
    }

    private static ClienteFormViewModel Mapear(Cliente cliente)
    {
        return new ClienteFormViewModel
        {
            Id = cliente.Id,
            Nombre = cliente.Nombre,
            Zona = cliente.Zona ?? string.Empty,
            Categoria = cliente.Categoria,
            CodigoSap = cliente.CodigoSap,
            FactorGeneral = cliente.FactorGeneral,
            FactorStreamline = cliente.FactorStreamline,
            Direccion = cliente.Direccion,
            Email = cliente.Email,
            Telefono = cliente.Telefono,
            Apellido = cliente.Apellido,
            Activo = cliente.Activo
        };
    }

    private void CargarZonas()
    {
        ViewBag.Zonas = ZonaCatalogo.Disponibles;
    }

    private void ValidarZona(ClienteFormViewModel model)
    {
        if (!ZonaCatalogo.Disponibles.Contains(model.Zona, StringComparer.Ordinal))
        {
            ModelState.AddModelError(nameof(model.Zona), "Selecciona una zona válida.");
        }
    }
}
