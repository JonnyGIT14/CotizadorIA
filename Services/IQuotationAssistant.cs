using CotizadorIA.Models;

namespace CotizadorIA.Services;

public interface IQuotationAssistant
{
    Task<QuotationAnalysisResult> AnalyzeAsync(
        QuotationAnalysisRequest request,
        CancellationToken cancellationToken);
}
