namespace CotizadorIA.Models;

public static class ZonaCatalogo
{
    public static IReadOnlyList<string> Disponibles { get; } =
        new[] { "Norte", "Sur", "Centro" };
}
