using CotizadorIA.Data;
using CotizadorIA.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CotizadorIA.Controllers;

[Authorize(Roles = "Administrador")]
public class ProductoController : Controller
{
    private readonly ProductoData _productoData;
    private readonly ApplicationDbContext _context;

    public ProductoController(ProductoData productoData, ApplicationDbContext context)
    {
        _productoData = productoData;
        _context = context;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var productos = await _productoData.ObtenerProductosAsync(incluirInactivos: true, cancellationToken);
        return View(productos);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new ProductoFormViewModel();
        await CargarSubfamiliasAsync(model, cancellationToken);
        return View("Form", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProductoFormViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            await CargarSubfamiliasAsync(model, cancellationToken);
            return View("Form", model);
        }

        if (!await _context.SubfamiliasProducto.AnyAsync(
                x => x.Id == model.SubfamiliaProductoId,
                cancellationToken))
        {
            ModelState.AddModelError(
                nameof(model.SubfamiliaProductoId),
                "Selecciona una subfamilia existente.");
            await CargarSubfamiliasAsync(model, cancellationToken);
            return View("Form", model);
        }

        try
        {
            var producto = Mapear(model);
            await _productoData.CrearProductoAsync(producto, cancellationToken);
            TempData["SuccessMessage"] = "Producto creado correctamente.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.CodigoCatalogo), ex.Message);
            await CargarSubfamiliasAsync(model, cancellationToken);
            return View("Form", model);
        }
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var producto = await _productoData.ObtenerProductoAsync(id, cancellationToken);
        if (producto is null)
        {
            return NotFound();
        }

        var model = Mapear(producto);
        await CargarSubfamiliasAsync(model, cancellationToken);
        return View("Form", model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ProductoFormViewModel model, CancellationToken cancellationToken)
    {
        if (id != model.Id)
        {
            return BadRequest();
        }

        if (!ModelState.IsValid)
        {
            await CargarSubfamiliasAsync(model, cancellationToken);
            return View("Form", model);
        }

        if (!await _context.SubfamiliasProducto.AnyAsync(
                x => x.Id == model.SubfamiliaProductoId,
                cancellationToken))
        {
            ModelState.AddModelError(
                nameof(model.SubfamiliaProductoId),
                "Selecciona una subfamilia existente.");
            await CargarSubfamiliasAsync(model, cancellationToken);
            return View("Form", model);
        }

        try
        {
            var producto = Mapear(model);
            var actualizado = await _productoData.ActualizarProductoAsync(id, producto, cancellationToken);
            if (actualizado is null)
            {
                return NotFound();
            }

            TempData["SuccessMessage"] = "Producto actualizado correctamente.";
            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(model.CodigoCatalogo), ex.Message);
            await CargarSubfamiliasAsync(model, cancellationToken);
            return View("Form", model);
        }
    }

    private async Task CargarSubfamiliasAsync(
        ProductoFormViewModel model,
        CancellationToken cancellationToken)
    {
        var subfamilias = await _context.SubfamiliasProducto
            .AsNoTracking()
            .Include(x => x.Familia)
            .OrderBy(x => x.Familia.Id)
            .ThenBy(x => x.Nombre)
            .ToListAsync(cancellationToken);

        ViewBag.Subfamilias = subfamilias;
        model.Familia = subfamilias
            .FirstOrDefault(x => x.Id == model.SubfamiliaProductoId)?
            .Familia.Nombre ?? string.Empty;
    }

    private static Producto Mapear(ProductoFormViewModel model)
    {
        return new Producto
        {
            Id = model.Id,
            CodigoCatalogo = model.CodigoCatalogo,
            Descripcion = model.Descripcion,
            Unidad = model.Unidad,
            SubfamiliaProductoId = model.SubfamiliaProductoId,
            Calibre = model.Calibre,
            Caudal = model.Caudal,
            Espaciamiento = model.Espaciamiento,
            Clasificacion = model.Clasificacion,
            SemanasEntrega = model.SemanasEntrega,
            CantidadMinima = model.CantidadMinima,
            CantidadMinimaTexto = model.CantidadMinimaTexto,
            PrecioLista = model.PrecioLista,
            Activo = model.Activo
        };
    }

    private static ProductoFormViewModel Mapear(Producto producto)
    {
        return new ProductoFormViewModel
        {
            Id = producto.Id,
            CodigoCatalogo = string.IsNullOrWhiteSpace(producto.CodigoCatalogo)
                ? producto.Codigo
                : producto.CodigoCatalogo,
            Descripcion = string.IsNullOrWhiteSpace(producto.Descripcion)
                ? producto.Nombre
                : producto.Descripcion,
            Unidad = producto.Unidad,
            Familia = producto.Subfamilia.Familia.Nombre,
            SubfamiliaProductoId = producto.SubfamiliaProductoId,
            Calibre = producto.Calibre,
            Caudal = producto.Caudal,
            Espaciamiento = producto.Espaciamiento,
            Clasificacion = producto.Clasificacion,
            SemanasEntrega = producto.SemanasEntrega,
            CantidadMinima = producto.CantidadMinima,
            CantidadMinimaTexto = producto.CantidadMinimaTexto,
            PrecioLista = producto.PrecioLista,
            Activo = producto.Activo
        };
    }
}
