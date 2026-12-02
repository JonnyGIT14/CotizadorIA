namespace CotizadorIA.Models;

public class Cultivo
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int GrupoCultivoId { get; set; }
    public bool Activo { get; set; } = true;

    public GrupoCultivo Grupo { get; set; } = null!;
}
