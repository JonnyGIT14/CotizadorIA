namespace CotizadorIA.Models;

public class ImportacionCarga
{
    public int Id { get; set; }
    public string Usuario { get; set; } = string.Empty;
    public string Entidad { get; set; } = string.Empty;
    public string NombreArchivo { get; set; } = string.Empty;
    public string ColumnasJson { get; set; } = "[]";
    public string MapeoJson { get; set; } = "{}";
    public DateTime FechaCreacion { get; set; } = DateTime.UtcNow;
    public int RegistrosCreados { get; set; }
    public int RegistrosActualizados { get; set; }
    public int RegistrosConError { get; set; }
    public ICollection<ImportacionFila> Filas { get; set; } = new List<ImportacionFila>();
}
