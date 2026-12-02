using System.ComponentModel.DataAnnotations;

namespace CotizadorIA.Models;

public class ProductoFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(50)]
    [RegularExpression(
        InputValidationPatterns.CodigoAlfanumerico,
        ErrorMessage = "El SKU solo puede incluir letras, números, guion y guion bajo.")]
    public string CodigoCatalogo { get; set; } = string.Empty;

    [Required, StringLength(500)]
    [RegularExpression(
        InputValidationPatterns.TextoLibre,
        ErrorMessage = "La descripción contiene caracteres no permitidos.")]
    public string Descripcion { get; set; } = string.Empty;

    [Required, StringLength(20)]
    [RegularExpression(
        InputValidationPatterns.TextoLibre,
        ErrorMessage = "La unidad contiene caracteres no permitidos.")]
    public string Unidad { get; set; } = "PZA";

    [Required, StringLength(120)]
    [RegularExpression(
        InputValidationPatterns.LetrasYEspacios,
        ErrorMessage = "La familia solo puede incluir letras y espacios.")]
    public string Familia { get; set; } = string.Empty;

    [Required, StringLength(160)]
    [RegularExpression(
        InputValidationPatterns.LetrasYEspacios,
        ErrorMessage = "La subfamilia solo puede incluir letras y espacios.")]
    public string Subfamilia { get; set; } = string.Empty;

    [StringLength(100)]
    [RegularExpression(
        InputValidationPatterns.TextoLibre,
        ErrorMessage = "El calibre contiene caracteres no permitidos.")]
    public string? Calibre { get; set; }

    [StringLength(100)]
    [RegularExpression(
        InputValidationPatterns.TextoLibre,
        ErrorMessage = "El caudal contiene caracteres no permitidos.")]
    public string? Caudal { get; set; }

    [StringLength(100)]
    [RegularExpression(
        InputValidationPatterns.TextoLibre,
        ErrorMessage = "El espaciamiento contiene caracteres no permitidos.")]
    public string? Espaciamiento { get; set; }

    [Required, StringLength(100)]
    [RegularExpression(
        InputValidationPatterns.LetrasYEspacios,
        ErrorMessage = "La clasificación solo puede incluir letras y espacios.")]
    public string Clasificacion { get; set; } = string.Empty;

    [Range(typeof(decimal), "0", "10000")]
    public decimal? SemanasEntrega { get; set; }

    [Range(typeof(decimal), "0", "100000000")]
    public decimal? CantidadMinima { get; set; }

    [StringLength(100)]
    [RegularExpression(
        InputValidationPatterns.TextoLibre,
        ErrorMessage = "El mínimo mostrado contiene caracteres no permitidos.")]
    public string? CantidadMinimaTexto { get; set; }

    [Range(typeof(decimal), "0", "999999999999")]
    public decimal PrecioLista { get; set; }

    public bool Activo { get; set; } = true;
}
