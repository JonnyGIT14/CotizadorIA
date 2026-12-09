using ClosedXML.Excel;
using CotizadorIA.Data;
using CotizadorIA.Models;
using CotizadorIA.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CotizadorIA.Tests;

public class ExcelImportServiceTests
{
    [Fact]
    public async Task UploadSuggestsKnownColumnsAndReusableProfile()
    {
        await using var context = CreateContext();
        var service = new ExcelImportService(context);
        var file = CreateWorkbook(
            ["Customer Name", "Category", "Zone", "General Factor", "SAP Code"],
            ["Acme", "Dealer", "Norte", "0.8", "SAP-01"]);

        var carga = await service.CrearCargaAsync(file, "Cliente", "admin@example.com", CancellationToken.None);
        var mapeo = await service.ObtenerMapeoAsync(carga.Id, "admin@example.com", null, CancellationToken.None);

        Assert.NotNull(mapeo);
        Assert.Equal("Nombre", CampoMapeado(mapeo!, "Customer Name"));
        Assert.Equal("Categoria", CampoMapeado(mapeo, "Category"));
        Assert.Equal("FactorGeneral", CampoMapeado(mapeo, "General Factor"));

        Assert.True(await service.GuardarMapeoAsync(
            carga.Id,
            "admin@example.com",
            mapeo.Columnas,
            "Formato clientes",
            CancellationToken.None));

        var perfil = await context.ImportacionPerfiles.SingleAsync();
        var reaplicado = await service.ObtenerMapeoAsync(carga.Id, "admin@example.com", perfil.Id, CancellationToken.None);
        Assert.NotNull(reaplicado);
        Assert.Equal(perfil.Id, reaplicado!.PerfilId);
        Assert.Equal("CodigoSap", CampoMapeado(reaplicado!, "SAP Code"));
    }

    [Fact]
    public async Task ProductSkuSynonymsAreSuggestedAutomatically()
    {
        await using var context = CreateContext();
        var service = new ExcelImportService(context);
        var file = CreateWorkbook(
            ["Product Code", "Item Number", "Description"],
            ["SKU-1", "SKU-1", "Product"]);

        var carga = await service.CrearCargaAsync(file, "Producto", "admin@example.com", CancellationToken.None);
        var mapeo = await service.ObtenerMapeoAsync(carga.Id, "admin@example.com", null, CancellationToken.None);

        Assert.NotNull(mapeo);
        Assert.Equal(1, mapeo!.Columnas.Count(x => x.CampoSistema == "Sku"));
        Assert.Equal("Sku", CampoMapeado(mapeo, "Product Code"));
    }

    [Fact]
    public async Task ExactSpanishAndSystemNamesAreSuggestedButUnknownColumnsStayManual()
    {
        await using var context = CreateContext();
        var service = new ExcelImportService(context);
        var file = CreateWorkbook(
            ["Nombre", "Categoria", "Zona", "FactorGeneral", "Observaciones libres"],
            ["Acme", "Dealer", "Norte", "0.8", "Texto sin relación"]);

        var carga = await service.CrearCargaAsync(file, "Cliente", "admin@example.com", CancellationToken.None);
        var mapeo = await service.ObtenerMapeoAsync(carga.Id, "admin@example.com", null, CancellationToken.None);

        Assert.NotNull(mapeo);
        Assert.Equal("Nombre", CampoMapeado(mapeo!, "Nombre"));
        Assert.Equal("Categoria", CampoMapeado(mapeo, "Categoria"));
        Assert.Equal("Zona", CampoMapeado(mapeo, "Zona"));
        Assert.Equal("FactorGeneral", CampoMapeado(mapeo, "FactorGeneral"));
        Assert.Equal(string.Empty, CampoMapeado(mapeo, "Observaciones libres"));
        Assert.NotEmpty(mapeo.Campos);
    }

    [Fact]
    public async Task ProductImportUsesExistingFamilyAndSubfamily()
    {
        await using var context = CreateContext();
        var familia = new FamiliaProducto { Nombre = "Streamline" };
        context.FamiliasProducto.Add(familia);
        await context.SaveChangesAsync();
        var subfamilia = new SubfamiliaProducto { Nombre = "Drip Line", FamiliaProductoId = familia.Id };
        context.SubfamiliasProducto.Add(subfamilia);
        await context.SaveChangesAsync();

        var service = new ExcelImportService(context);
        var file = CreateWorkbook(
            ["SKU", "Description", "Unit", "Family", "Subfamily", "Classification", "List Price"],
            ["SKU-10", "Drip product", "PZA", "streamline", "drip line", "Irrigation", "12,5"]);
        var carga = await service.CrearCargaAsync(file, "Producto", "admin@example.com", CancellationToken.None);
        var mapeo = await service.ObtenerMapeoAsync(carga.Id, "admin@example.com", null, CancellationToken.None);

        Assert.NotNull(mapeo);
        Assert.True(await service.GuardarMapeoAsync(
            carga.Id,
            "admin@example.com",
            mapeo!.Columnas,
            null,
            CancellationToken.None));

        var previa = await service.ObtenerResumenAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(previa);
        Assert.Equal(1, previa!.Nuevos);
        Assert.Equal(0, previa.Errores);

        var resultado = await service.ProcesarAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(resultado);
        var producto = await context.Productos.SingleAsync();
        Assert.Equal("SKU-10", producto.CodigoCatalogo);
        Assert.Equal(subfamilia.Id, producto.SubfamiliaProductoId);
        Assert.Equal(12.5m, producto.PrecioLista);
    }

    [Fact]
    public async Task EmptyCellsPreserveExistingCustomerDataDuringUpdate()
    {
        await using var context = CreateContext();
        context.Clientes.Add(new Cliente
        {
            ClaveImportacion = "existing-key",
            CodigoSap = "SAP-1",
            Nombre = "Existing Customer",
            Categoria = CategoriaCliente.Dealer,
            Zona = "Norte",
            FactorGeneral = 0.6m,
            Direccion = "Existing address"
        });
        await context.SaveChangesAsync();

        var service = new ExcelImportService(context);
        var file = CreateWorkbook(
            ["SAP Code", "Name", "Category", "Zone", "General Factor", "Address"],
            ["", "Existing Customer", "Dealer", "", "", "Existing address"]);
        var carga = await service.CrearCargaAsync(file, "Cliente", "admin@example.com", CancellationToken.None);
        var mapeo = await service.ObtenerMapeoAsync(carga.Id, "admin@example.com", null, CancellationToken.None);
        Assert.NotNull(mapeo);
        Assert.True(await service.GuardarMapeoAsync(
            carga.Id,
            "admin@example.com",
            mapeo!.Columnas,
            null,
            CancellationToken.None));

        var previa = await service.ObtenerResumenAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(previa);
        Assert.Equal(1, previa!.Actualizaciones);
        Assert.Equal(0, previa.Errores);

        await service.ProcesarAsync(carga.Id, "admin@example.com", CancellationToken.None);
        var actualizado = await context.Clientes.SingleAsync();
        Assert.Equal("SAP-1", actualizado.CodigoSap);
        Assert.Equal("Existing Customer", actualizado.Nombre);
        Assert.Equal(CategoriaCliente.Dealer, actualizado.Categoria);
        Assert.Equal("Norte", actualizado.Zona);
        Assert.Equal(0.6m, actualizado.FactorGeneral);
        Assert.Equal("Existing address", actualizado.Direccion);
    }

    [Fact]
    public async Task CorrectingAnInvalidRowRemovesErrorAndAllowsProcessing()
    {
        await using var context = CreateContext();
        var service = new ExcelImportService(context);
        var file = CreateWorkbook(
            ["Name", "Category", "Zone", "General Factor"],
            ["Acme", "Dealer", "Norte", "invalid"],
            ["Beta", "Dealer", "Sur", "75%"]);

        var carga = await service.CrearCargaAsync(file, "Cliente", "admin@example.com", CancellationToken.None);
        var mapeo = await service.ObtenerMapeoAsync(carga.Id, "admin@example.com", null, CancellationToken.None);
        Assert.NotNull(mapeo);
        Assert.True(await service.GuardarMapeoAsync(
            carga.Id,
            "admin@example.com",
            mapeo!.Columnas,
            null,
            CancellationToken.None));

        var vistaPrevia = await service.ObtenerResumenAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(vistaPrevia);
        Assert.Equal(1, vistaPrevia!.Errores);
        Assert.Equal(1, vistaPrevia.Nuevos);

        var filaConError = vistaPrevia.Filas.Single(x => x.Estado == "Error");
        var correccion = await service.ObtenerCorreccionAsync(
            carga.Id,
            filaConError.Id,
            "admin@example.com",
            CancellationToken.None);
        Assert.NotNull(correccion);
        correccion!.Datos["FactorGeneral"] = "0.9";
        Assert.True(await service.GuardarCorreccionAsync(
            carga.Id,
            filaConError.Id,
            "admin@example.com",
            correccion.Datos,
            CancellationToken.None));

        var despuesDeCorregir = await service.ObtenerResumenAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(despuesDeCorregir);
        Assert.Equal(2, despuesDeCorregir!.Nuevos);
        Assert.Equal(0, despuesDeCorregir.Errores);

        var procesado = await service.ProcesarAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(procesado);
        Assert.Equal(2, procesado!.Procesados);
        Assert.Equal(2, await context.Clientes.CountAsync());
        Assert.Equal(0.75m, (await context.Clientes.SingleAsync(x => x.Nombre == "Beta")).FactorGeneral);
    }

    [Fact]
    public async Task ProcessingIsBlockedWhileARowStillHasErrors()
    {
        await using var context = CreateContext();
        var service = new ExcelImportService(context);
        var file = CreateWorkbook(
            ["Name", "Category", "Zone", "General Factor"],
            ["Acme", "Dealer", "Norte", "invalid"]);

        var carga = await service.CrearCargaAsync(file, "Cliente", "admin@example.com", CancellationToken.None);
        var mapeo = await service.ObtenerMapeoAsync(carga.Id, "admin@example.com", null, CancellationToken.None);
        Assert.NotNull(mapeo);
        Assert.True(await service.GuardarMapeoAsync(
            carga.Id,
            "admin@example.com",
            mapeo!.Columnas,
            null,
            CancellationToken.None));

        var previa = await service.ObtenerResumenAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(previa);
        Assert.Equal(1, previa!.Errores);

        var filaConError = previa.Filas.Single(x => x.Estado == "Error");
        var correccion = await service.ObtenerCorreccionAsync(
            carga.Id,
            filaConError.Id,
            "admin@example.com",
            CancellationToken.None);
        Assert.NotNull(correccion);
        correccion!.Datos["FactorGeneral"] = "still-invalid";
        Assert.True(await service.GuardarCorreccionAsync(
            carga.Id,
            filaConError.Id,
            "admin@example.com",
            correccion.Datos,
            CancellationToken.None));

        var despuesDeCorregir = await service.ObtenerResumenAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(despuesDeCorregir);
        Assert.Equal(1, despuesDeCorregir!.Errores);
        Assert.Single(despuesDeCorregir.Filas);
        Assert.Equal("Error", despuesDeCorregir.Filas[0].Estado);

        var resultado = await service.ProcesarAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(resultado);
        Assert.Equal(1, resultado!.Errores);
        Assert.Equal(0, resultado.Procesados);
        Assert.Equal(0, await context.Clientes.CountAsync());
    }

    [Fact]
    public async Task HistoricalRowCanBeRecoveredWhenMappedDataIsEmpty()
    {
        await using var context = CreateContext();
        var service = new ExcelImportService(context);
        var file = CreateWorkbook(
            ["Name", "Category", "Zone", "General Factor"],
            ["Acme", "Dealer", "Norte", "invalid"]);

        var carga = await service.CrearCargaAsync(file, "Cliente", "admin@example.com", CancellationToken.None);
        var mapeo = await service.ObtenerMapeoAsync(carga.Id, "admin@example.com", null, CancellationToken.None);
        Assert.NotNull(mapeo);
        Assert.True(await service.GuardarMapeoAsync(
            carga.Id,
            "admin@example.com",
            mapeo!.Columnas,
            null,
            CancellationToken.None));

        var fila = await context.ImportacionFilas.SingleAsync();
        fila.DatosJson = "{}";
        fila.ErrorJson = "{invalid";
        await context.SaveChangesAsync();

        var resumen = await service.ObtenerResumenAsync(carga.Id, "admin@example.com", CancellationToken.None);
        Assert.NotNull(resumen);
        Assert.Single(resumen!.Filas);
        Assert.Equal("Error", resumen.Filas[0].Estado);

        var correccion = await service.ObtenerCorreccionAsync(
            carga.Id,
            fila.Id,
            "admin@example.com",
            CancellationToken.None);
        Assert.NotNull(correccion);
        Assert.Equal("Acme", correccion!.Datos["Nombre"]);
    }

    private static ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static IFormFile CreateWorkbook(string[] headers, params string[][] rows)
    {
        var stream = new MemoryStream();
        using (var workbook = new XLWorkbook())
        {
            var sheet = workbook.AddWorksheet("Data");
            for (var column = 0; column < headers.Length; column++)
            {
                sheet.Cell(1, column + 1).Value = headers[column];
            }

            for (var row = 0; row < rows.Length; row++)
            {
                for (var column = 0; column < rows[row].Length; column++)
                {
                    sheet.Cell(row + 2, column + 1).Value = rows[row][column];
                }
            }

            workbook.SaveAs(stream);
        }

        stream.Position = 0;
        return new FormFile(stream, 0, stream.Length, "Archivo", "clientes.xlsx")
        {
            Headers = new HeaderDictionary(),
            ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet"
        };
    }

    private static string CampoMapeado(ImportacionMapeoViewModel model, string columna)
    {
        return model.Columnas.Single(x => x.ColumnaExcel == columna).CampoSistema;
    }
}
