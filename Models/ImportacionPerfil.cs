namespace CotizadorIA.Models;

public class ImportacionPerfil
{
    public int Id { get; set; }
    public string Usuario { get; set; } = string.Empty;
    public string Entidad { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string MapeoJson { get; set; } = "{}";
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
}
