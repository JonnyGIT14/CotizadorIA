using System.ComponentModel.DataAnnotations;

namespace CotizadorIA.Models;

public class CotizacionFormViewModel : IValidatableObject
{
    [Range(1, int.MaxValue, ErrorMessage = "Selecciona un cliente.")]
    public int ClienteId { get; set; }

    [DataType(DataType.Date)]
    public DateTime FechaCotizacion { get; set; } = DateTime.Today;

    [DataType(DataType.Date)]
    [Required(ErrorMessage = "Captura la fecha de vigencia.")]
    public DateTime? FechaVigencia { get; set; }

    [Required(ErrorMessage = "Captura el tipo de cambio.")]
    [Range(typeof(decimal), "0.000001", "999999999", ErrorMessage = "El tipo de cambio debe ser mayor que cero.")]
    public decimal? TipoCambio { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Selecciona un cultivo.")]
    public int CultivoId { get; set; }

    [Range(typeof(decimal), "0", "20")]
    public decimal PorcentajeDescuento { get; set; }

    public bool AplicarIva { get; set; }

    public bool ProyectoGrowSphere { get; set; }

    [StringLength(4000, ErrorMessage = "Las observaciones no pueden exceder 4000 caracteres.")]
    public string? Observaciones { get; set; }

    public List<CotizacionLineaFormViewModel> Lineas { get; set; } = new();

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var fechaMinima = new DateTime(2000, 1, 1);
        var fechaMaxima = new DateTime(2100, 12, 31);

        if (FechaCotizacion.Date < fechaMinima || FechaCotizacion.Date > fechaMaxima)
        {
            yield return new ValidationResult(
                "La fecha de cotización no es válida.",
                new[] { nameof(FechaCotizacion) });
        }

        if (FechaVigencia is not DateTime fechaVigencia)
        {
            yield break;
        }

        if (fechaVigencia.Date < fechaMinima || fechaVigencia.Date > fechaMaxima)
        {
            yield return new ValidationResult(
                "La fecha de vigencia no es válida.",
                new[] { nameof(FechaVigencia) });
        }
        else if (fechaVigencia.Date < FechaCotizacion.Date)
        {
            yield return new ValidationResult(
                "La vigencia debe ser igual o posterior a la fecha de cotización.",
                new[] { nameof(FechaVigencia) });
        }
    }
}

public class CotizacionLineaFormViewModel
{
    public int? ProductoId { get; set; }

    public bool EsTercero { get; set; }

    public string CodigoCatalogo { get; set; } = string.Empty;

    public string DescripcionProducto { get; set; } = string.Empty;

    public string Unidad { get; set; } = string.Empty;

    public decimal? PrecioBase { get; set; }

    [Range(typeof(decimal), "0.001", "999999999", ErrorMessage = "La cantidad debe ser mayor que cero.")]
    public decimal Cantidad { get; set; } = 1;
}
