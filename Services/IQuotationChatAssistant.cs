using CotizadorIA.Models;

namespace CotizadorIA.Services;

public interface IQuotationChatAssistant
{
    Task<string> ChatAsync(
        QuotationChatRequest request,
        QuotationAnalysisRequest context,
        CancellationToken cancellationToken);
}
