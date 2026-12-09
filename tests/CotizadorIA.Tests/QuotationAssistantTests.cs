using CotizadorIA.Models;
using CotizadorIA.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace CotizadorIA.Tests;

public class QuotationAssistantTests
{
    [Fact]
    public async Task AnalyzeAsync_GeneraResumenYDetectaDuplicados()
    {
        var service = new RuleBasedQuotationAssistant();
        var request = new QuotationAnalysisRequest
        {
            Cliente = "Cliente Norte",
            Zona = "Norte",
            Moneda = "USD",
            Cultivo = "Tomate",
            Lineas =
            [
                new QuotationAnalysisLine
                {
                    Codigo = "SKU-1",
                    Descripcion = "Producto uno",
                    Unidad = "PZA",
                    Cantidad = 1200
                },
                new QuotationAnalysisLine
                {
                    Codigo = "SKU-1",
                    Descripcion = "Producto uno",
                    Unidad = "PZA",
                    Cantidad = 10
                }
            ]
        };

        var result = await service.AnalyzeAsync(
            request,
            CancellationToken.None);

        Assert.Contains("Cliente Norte", result.ResumenComercial);
        Assert.Contains(result.Recomendaciones,
            x => x.Contains("duplicados", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Recomendaciones,
            x => x.Contains("cantidades considerablemente altas",
                StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AnalyzeAsync_SinObservacionesAgregaRecomendacion()
    {
        var service = new RuleBasedQuotationAssistant();
        var result = await service.AnalyzeAsync(
            new QuotationAnalysisRequest
            {
                Cliente = "Cliente Sur",
                Zona = "Sur",
                Cultivo = "Maiz"
            },
            CancellationToken.None);

        Assert.Contains(result.Recomendaciones,
            x => x.Contains("observaciones comerciales",
                StringComparison.OrdinalIgnoreCase));
        Assert.Contains(result.Recomendaciones,
            x => x.Contains("obligatoria incompleta",
                StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AnalyzeAsync_CuandoOllamaEstaDeshabilitadoUsaRespaldoLocal()
    {
        var assistant = new OllamaQuotationAssistant(
            new HttpClient(),
            Options.Create(new OllamaOptions { Enabled = false }),
            NullLogger<OllamaQuotationAssistant>.Instance);

        var result = await assistant.AnalyzeAsync(
            new QuotationAnalysisRequest
            {
                Cliente = "Cliente Local",
                Zona = "Norte"
            },
            CancellationToken.None);

        Assert.Contains("Cliente Local", result.ResumenComercial);
        Assert.NotEmpty(result.Recomendaciones);
    }

    [Fact]
    public async Task ChatAsync_CuandoOllamaEstaDeshabilitadoInformaElProblema()
    {
        var assistant = new OllamaQuotationAssistant(
            new HttpClient(),
            Options.Create(new OllamaOptions { Enabled = false }),
            NullLogger<OllamaQuotationAssistant>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            assistant.ChatAsync(
                new QuotationChatRequest
                {
                    CotizacionId = 1,
                    Message = "¿Qué falta?"
                },
                new QuotationAnalysisRequest
                {
                    CotizacionId = 1,
                    Cliente = "Cliente Local"
                },
                CancellationToken.None));
    }
}
