namespace CotizadorIA.Models;

public class ImportacionFila
{
    public int Id { get; set; }
    public int ImportacionCargaId { get; set; }
    public int NumeroFila { get; set; }
    public string DatosOrigenJson { get; set; } = "{}";
    public string DatosJson { get; set; } = "{}";
    public string Estado { get; set; } = "Pendiente";
    public string? ErrorJson { get; set; }
    public int? EntidadId { get; set; }

    public ImportacionCarga Importacion { get; set; } = null!;
}
