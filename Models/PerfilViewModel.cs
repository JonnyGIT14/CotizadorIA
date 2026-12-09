namespace CotizadorIA.Models;

public sealed class PerfilViewModel
{
    public required string NombreCompleto { get; init; }
    public required string Usuario { get; init; }
    public required string Email { get; init; }
    public required string Rol { get; init; }
    public DateTime FechaCreacion { get; init; }
    public DateTime? FechaUltimoAcceso { get; init; }
    public string IdiomaPreferido { get; init; } = "es-MX";
    public string TemaPreferido { get; init; } = "system";
}
