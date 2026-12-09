using ClosedXML.Excel;
using CotizadorIA.Models;
using CotizadorIA.Services;

namespace CotizadorIA.Tests;

public class CotizacionExcelExporterTests
{
    [Fact]
    public void Crear_ExportaLasColumnasYValoresDeLaLista()
    {
        var fecha = new DateTime(2026, 12, 3);
        var lineas = new[]
        {
            new CotizacionLineaListadoViewModel
            {
                Folio = "COT-001",
                Zona = "Norte",
                Cliente = "Cliente de prueba",
                Vendedor = "Vendedor de prueba",
                Fecha = fecha,
                Cultivo = "Aguacate",
                GrupoCultivo = "RM AVOCADO",
                FamiliaProducto = "Riego",
                Sku = "SKU-01",
                Descripcion = "Producto de prueba",
                Cantidad = 2.5m,
                PrecioUnitario = 100m,
                Descuento = 15m,
                Total = 212.5m
            }
        };

        var contenido = CotizacionExcelExporter.Crear(lineas);
        using var stream = new MemoryStream(contenido);
        using var workbook = new XLWorkbook(stream);
        var hoja = workbook.Worksheet("Cotizaciones");

        var encabezados = Enumerable.Range(1, 14)
            .Select(columna => hoja.Cell(1, columna).GetString())
            .ToArray();

        Assert.Equal(
            new[]
            {
                "Folio", "Zona", "Cliente", "Vendedor", "Fecha", "Cultivo",
                "Grupo cultivo", "Familia de producto", "SKU", "Descripción",
                "QTY", "PU", "Descuento", "Total (USD)"
            },
            encabezados);
        Assert.Equal(2, hoja.LastRowUsed()!.RowNumber());
        Assert.Equal("COT-001", hoja.Cell(2, 1).GetString());
        Assert.Equal(fecha, hoja.Cell(2, 5).GetDateTime());
        Assert.Equal(2.5, hoja.Cell(2, 11).Value.GetNumber());
        Assert.Equal(100, hoja.Cell(2, 12).Value.GetNumber());
        Assert.Equal(15, hoja.Cell(2, 13).Value.GetNumber());
        Assert.Equal(212.5, hoja.Cell(2, 14).Value.GetNumber());
    }
}
