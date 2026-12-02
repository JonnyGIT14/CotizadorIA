namespace CotizadorIA.Models;

public class GrupoCultivo
{
    public int Id { get; set; }
    public string Nombre { get; set; } = string.Empty;

    public ICollection<Cultivo> Cultivos { get; set; } = new List<Cultivo>();
}
