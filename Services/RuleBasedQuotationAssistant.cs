using System.Globalization;
using CotizadorIA.Models;

namespace CotizadorIA.Services;

public class RuleBasedQuotationAssistant : IQuotationAssistant
{
    public Task<QuotationAnalysisResult> AnalyzeAsync(
        QuotationAnalysisRequest request,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var cliente = string.IsNullOrWhiteSpace(request.Cliente)
            ? "el cliente"
            : request.Cliente.Trim();
        var zona = string.IsNullOrWhiteSpace(request.Zona)
            ? "sin zona definida"
            : request.Zona.Trim();
        var moneda = string.IsNullOrWhiteSpace(request.Moneda)
            ? "USD"
            : request.Moneda.Trim();
        var lineas = request.Lineas.Where(x =>
            !string.IsNullOrWhiteSpace(x.Codigo)
            || !string.IsNullOrWhiteSpace(x.Descripcion)).ToArray();

        var resumen = lineas.Length == 0
            ? $"Se ha preparado una propuesta comercial para {cliente} correspondiente a la zona {zona}. Aún no se han agregado productos a la cotización."
            : $"Se ha elaborado una propuesta comercial para {cliente} correspondiente a la zona {zona}. La cotización contempla {lineas.Length} producto{(lineas.Length == 1 ? "" : "s")} y las cantidades solicitadas, presentadas en {moneda} para su evaluación económica.";

        var recomendaciones = new List<string>();
        if (string.IsNullOrWhiteSpace(request.Observaciones))
        {
            recomendaciones.Add("Falta capturar observaciones comerciales.");
        }
        if (lineas.Length == 0)
        {
            recomendaciones.Add("Revisar información obligatoria incompleta: agrega al menos un producto.");
        }

        var duplicados = lineas
            .Where(x => !string.IsNullOrWhiteSpace(x.Codigo))
            .GroupBy(x => x.Codigo.Trim(), StringComparer.OrdinalIgnoreCase)
            .Where(x => x.Count() > 1)
            .Select(x => x.Key)
            .ToArray();
        if (duplicados.Length > 0)
        {
            recomendaciones.Add(
                $"Existen productos duplicados: {string.Join(", ", duplicados)}. Verifica que no haya líneas repetidas.");
        }

        var cantidadesAltas = lineas
            .Where(x => x.Cantidad >= 1000m)
            .Select(x => string.IsNullOrWhiteSpace(x.Codigo)
                ? x.Descripcion
                : x.Codigo)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (cantidadesAltas.Length > 0)
        {
            recomendaciones.Add(
                $"Se detectan cantidades considerablemente altas en: {string.Join(", ", cantidadesAltas)}. Confirma disponibilidad y volumen antes de cerrar.");
        }

        if (lineas.Length >= 2)
        {
            recomendaciones.Add(
                "Verifica la compatibilidad técnica entre los productos seleccionados y confirma los complementarios que podrían requerirse.");
        }

        if (string.IsNullOrWhiteSpace(request.Cultivo))
        {
            recomendaciones.Add("Confirma el cultivo asociado a la cotización.");
        }

        if (recomendaciones.Count == 0)
        {
            recomendaciones.Add(
                "La información capturada está completa. Verifica una última vez que cantidades y observaciones comerciales sean correctas.");
        }

        return Task.FromResult(new QuotationAnalysisResult
        {
            ResumenComercial = resumen,
            Recomendaciones = recomendaciones
        });
    }
}
