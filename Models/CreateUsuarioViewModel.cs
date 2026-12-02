using System.ComponentModel.DataAnnotations;

namespace CotizadorIA.Models;

public class CreateUsuarioViewModel
{
    [Required]
    [RegularExpression(
        InputValidationPatterns.LetrasYEspacios,
        ErrorMessage = "El nombre solo puede incluir letras y espacios.")]
    public string Nombre { get; set; } = string.Empty;

    [Required]
    [RegularExpression(
        InputValidationPatterns.LetrasYEspacios,
        ErrorMessage = "El apellido solo puede incluir letras y espacios.")]
    public string ApellidoPaterno { get; set; } = string.Empty;

    [RegularExpression(
        InputValidationPatterns.LetrasYEspacios,
        ErrorMessage = "El apellido solo puede incluir letras y espacios.")]
    public string? ApellidoMaterno { get; set; }

    [Required]
    [EmailAddress]
    [StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    [MinLength(12, ErrorMessage = "La contraseña debe tener al menos 12 caracteres.")]
    [RegularExpression(
        InputValidationPatterns.PasswordSeguro,
        ErrorMessage = "La contraseña debe tener 12 caracteres e incluir mayúscula, minúscula, número y al menos uno de estos símbolos: ! @ # $ % .")]
    public string Password { get; set; } = string.Empty;

    [Range(1, int.MaxValue, ErrorMessage = "Debes seleccionar un rol.")]
    public int RolId { get; set; }

    public DateTime FechaCreacion { get; set; }
    public DateTime FechaModificacion { get; set; }
}
