using ClosedXML.Excel;
using CotizadorIA.Models;

namespace CotizadorIA.Services;

public static class CotizacionExcelExporter
{
    public static byte[] Crear(
        IReadOnlyList<CotizacionLineaListadoViewModel> lineas,
        IReadOnlyList<string>? encabezados = null,
        string nombreHoja = "Cotizaciones")
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add(nombreHoja);
        encabezados ??= new[]
        {
            "Folio", "Zona", "Cliente", "Vendedor", "Fecha", "Cultivo",
            "Grupo cultivo", "Familia de producto", "SKU", "Descripción",
            "QTY", "PU", "Descuento", "Total (USD)"
        };

        for (var index = 0; index < encabezados.Count; index++)
        {
            worksheet.Cell(1, index + 1).Value = encabezados[index];
        }

        var fila = 2;
        foreach (var linea in lineas)
        {
            worksheet.Cell(fila, 1).Value = linea.Folio;
            worksheet.Cell(fila, 2).Value = linea.Zona;
            worksheet.Cell(fila, 3).Value = linea.Cliente;
            worksheet.Cell(fila, 4).Value = linea.Vendedor;
            worksheet.Cell(fila, 5).Value = linea.Fecha;
            worksheet.Cell(fila, 6).Value = linea.Cultivo;
            worksheet.Cell(fila, 7).Value = linea.GrupoCultivo;
            worksheet.Cell(fila, 8).Value = linea.FamiliaProducto;
            worksheet.Cell(fila, 9).Value = linea.Sku;
            worksheet.Cell(fila, 10).Value = linea.Descripcion;
            worksheet.Cell(fila, 11).Value = linea.Cantidad;
            worksheet.Cell(fila, 12).Value = linea.PrecioUnitario;
            worksheet.Cell(fila, 13).Value = linea.Descuento;
            worksheet.Cell(fila, 14).Value = linea.Total;
            fila++;
        }

        worksheet.Range(1, 1, fila - 1, encabezados.Count).SetAutoFilter();
        worksheet.Range(1, 1, 1, encabezados.Count).Style.Font.Bold = true;
        worksheet.SheetView.FreezeRows(1);
        worksheet.Columns().AdjustToContents();
        worksheet.Column(3).Width = 28;
        worksheet.Column(4).Width = 24;
        worksheet.Column(10).Width = 48;
        worksheet.Column(5).Style.DateFormat.Format = "dd/mm/yyyy";
        worksheet.Column(11).Style.NumberFormat.Format = "#,##0.000";
        worksheet.Column(12).Style.NumberFormat.Format = "#,##0.00";
        worksheet.Column(13).Style.NumberFormat.Format = "0.00\"%\"";
        worksheet.Column(14).Style.NumberFormat.Format = "#,##0.00";

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }
}
