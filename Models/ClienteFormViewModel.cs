using System.ComponentModel.DataAnnotations;

namespace CotizadorIA.Models;

public class ClienteFormViewModel
{
    public int Id { get; set; }

    [Required, StringLength(250)]
    [RegularExpression(
        InputValidationPatterns.NombreComercial,
        ErrorMessage = "El nombre solo puede incluir letras, números, espacios y puntuación común.")]
    public string Nombre { get; set; } = string.Empty;

    [Required]
    [EnumDataType(typeof(CategoriaCliente))]
    public CategoriaCliente? Categoria { get; set; }

    [Required(ErrorMessage = "Selecciona una zona.")]
    public string Zona { get; set; } = string.Empty;

    [StringLength(50)]
    [RegularExpression(
        InputValidationPatterns.CodigoAlfanumerico,
        ErrorMessage = "El código SAP solo puede incluir letras, números, guion y guion bajo.")]
    public string? CodigoSap { get; set; }

    [Required(ErrorMessage = "Configura el factor general para poder cotizar a este cliente.")]
    [Range(typeof(decimal), "0", "1")]
    public decimal? FactorGeneral { get; set; }

    [Range(typeof(decimal), "0", "1")]
    public decimal? FactorStreamline { get; set; }

    [StringLength(1000)]
    [RegularExpression(
        InputValidationPatterns.TextoLibre,
        ErrorMessage = "La dirección contiene caracteres no permitidos.")]
    public string? Direccion { get; set; }

    [EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [StringLength(100)]
    [RegularExpression(
        InputValidationPatterns.Telefono,
        ErrorMessage = "El teléfono solo puede incluir números y los símbolos +, -, paréntesis y espacios.")]
    public string Telefono { get; set; } = string.Empty;

    [StringLength(150)]
    [RegularExpression(
        InputValidationPatterns.LetrasYEspacios,
        ErrorMessage = "El contacto solo puede incluir letras y espacios.")]
    public string Apellido { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;
}
