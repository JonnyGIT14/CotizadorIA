namespace CotizadorIA.Models;

public class QuotationAnalysisRequest
{
    public int? CotizacionId { get; set; }
    public int? ClienteId { get; set; }
    public string? Cliente { get; set; }
    public string? Zona { get; set; }
    public string Moneda { get; set; } = "USD";
    public string? Cultivo { get; set; }
    public string? Observaciones { get; set; }
    public IReadOnlyList<QuotationAnalysisLine> Lineas { get; set; } =
        Array.Empty<QuotationAnalysisLine>();
}

public class QuotationAnalysisLine
{
    public int? ProductoId { get; set; }
    public string Codigo { get; set; } = string.Empty;
    public string Descripcion { get; set; } = string.Empty;
    public string Unidad { get; set; } = string.Empty;
    public decimal Cantidad { get; set; }
    public decimal? PrecioNetoUnitario { get; set; }
}

public class QuotationAnalysisResult
{
    public string ResumenComercial { get; set; } = string.Empty;
    public IReadOnlyList<string> Recomendaciones { get; set; } =
        Array.Empty<string>();
}

public class OllamaOptions
{
    public bool Enabled { get; set; } = true;
    public string BaseUrl { get; set; } = "http://localhost:11434";
    public string Model { get; set; } = "qwen2.5:3b";
    public int TimeoutSeconds { get; set; } = 180;
}

public class QuotationChatRequest
{
    public int CotizacionId { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class QuotationChatResult
{
    public string Respuesta { get; set; } = string.Empty;
}
