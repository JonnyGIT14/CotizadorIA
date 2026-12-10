using System.Globalization;
using System.Text.RegularExpressions;

namespace CotizadorIA.Services;

public sealed class ContextoCalculoRiego
{
    public List<string>? Mensajes { get; set; }
    public PropuestaCalculoRiego? Propuesta { get; set; }
}

public sealed class PropuestaCalculoRiego
{
    public string? Tipo { get; set; }
    public decimal LongitudMetros { get; set; }
    public decimal SeparacionMetros { get; set; }
}

public sealed class DatosCalculoRiego
{
    public string? Tipo { get; set; }
    public string? Longitud { get; set; }
    public string? Separacion { get; set; }
}

public static class CalculoRiegoAsistente
{
    private const decimal MaximoMetros = 1000000m;
    private const decimal MinimoMetros = 0.000001m;
    private const decimal MaximoPiezas = 1000000m;
    private const string Medida = @"(?<![\d.,-])\d+(?:[.,]\d+)?\s*(?:kil[oó]metros?|cent[ií]metros?|metros?|km|cm|mts?|m)\b";

    public static bool ContextoValido(ContextoCalculoRiego contexto) =>
        contexto.Mensajes is { Count: > 0 and <= 6 }
        && contexto.Mensajes.All(x => !string.IsNullOrWhiteSpace(x) && x.Length <= 2000)
        && (contexto.Propuesta is null || PropuestaValida(contexto.Propuesta));

    public static PropuestaCalculoRiego? CrearPropuesta(DatosCalculoRiego datos, IReadOnlyList<string> mensajes)
    {
        var texto = string.Join("\n", mensajes);
        var tipo = datos.Tipo?.ToLowerInvariant();
        if (tipo is not ("paralelas" or "tramos")
            || !Regex.IsMatch(texto, tipo == "paralelas" ? @"\bparalel[oa]s?\b" : @"\btramos?\b",
                RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)
            || !TryLeerMedida(datos.Longitud, texto, out var longitud)
            || !TryLeerMedida(datos.Separacion, texto, out var separacion))
        {
            return null;
        }

        return new PropuestaCalculoRiego { Tipo = tipo, LongitudMetros = longitud, SeparacionMetros = separacion };
    }

    public static bool PropuestaValida(PropuestaCalculoRiego propuesta) =>
        propuesta.Tipo is "paralelas" or "tramos"
        && propuesta.LongitudMetros is >= MinimoMetros and <= MaximoMetros
        && propuesta.SeparacionMetros is >= MinimoMetros and <= MaximoMetros;

    public static bool TryCalcular(PropuestaCalculoRiego propuesta, out decimal cantidad)
    {
        cantidad = 0;
        if (!PropuestaValida(propuesta))
        {
            return false;
        }

        cantidad = decimal.Ceiling(propuesta.LongitudMetros / propuesta.SeparacionMetros)
            + (propuesta.Tipo == "paralelas" ? 1 : 0);
        return cantidad <= MaximoPiezas;
    }

    private static bool TryLeerMedida(string? dato, string texto, out decimal metros)
    {
        metros = 0;
        if (string.IsNullOrWhiteSpace(dato) || dato.Length > 40)
        {
            return false;
        }

        if (!TryInterpretarMedida(dato.Trim(), out var valor, out var unidad))
        {
            return false;
        }

        var coincidencias = Regex.Matches(texto, Medida, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        var existe = coincidencias.Cast<Match>().Any(x =>
            !Regex.IsMatch(texto[..x.Index], @"-\s*$")
            && TryInterpretarMedida(x.Value, out var valorOriginal, out var unidadOriginal)
            && valorOriginal == valor && unidadOriginal == unidad);
        if (!existe)
        {
            return false;
        }

        metros = unidad == "km" ? valor * 1000m : unidad == "cm" ? valor / 100m : valor;
        return metros is >= MinimoMetros and <= MaximoMetros;
    }

    private static bool TryInterpretarMedida(string dato, out decimal valor, out string unidad)
    {
        valor = 0;
        unidad = string.Empty;
        if (!Regex.IsMatch(dato, "^" + Medida + "$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant))
        {
            return false;
        }

        var partes = Regex.Match(dato, @"^(\d+(?:[.,]\d+)?)\s*(.+)$");
        if (!partes.Success || !decimal.TryParse(partes.Groups[1].Value.Replace(',', '.'),
                NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out valor)
            || valor > 100000000m)
        {
            return false;
        }

        var textoUnidad = partes.Groups[2].Value.ToLowerInvariant();
        unidad = textoUnidad.StartsWith("km") || textoUnidad.StartsWith("kil", StringComparison.Ordinal) ? "km"
            : textoUnidad.StartsWith("cm") || textoUnidad.StartsWith("cent", StringComparison.Ordinal) ? "cm" : "m";
        return true;
    }
}
