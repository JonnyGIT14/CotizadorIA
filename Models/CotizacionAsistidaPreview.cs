namespace CotizadorIA.Models;

public sealed class CotizacionAsistidaPreview
{
    public required CotizacionFormViewModel Formulario { get; init; }
    public required ResultadoCalculoCotizacion Calculo { get; init; }
    public required string Cliente { get; init; }
    public required string Cultivo { get; init; }
    public required string Revision { get; init; }
    public string? Aviso { get; init; }
}
