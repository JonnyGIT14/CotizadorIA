using System.ComponentModel.DataAnnotations;

namespace CotizadorIA.Models;

public class EditUsuarioViewModel
{
    public int Id { get; set; }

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

    [DataType(DataType.Password)]
    [RegularExpression(
        InputValidationPatterns.PasswordSeguro,
        ErrorMessage = "La nueva contraseña debe tener 12 caracteres e incluir mayúscula, minúscula, número y al menos uno de estos símbolos: ! @ # $ % .")]
    public string? NuevaPassword { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Debes seleccionar un rol.")]
    public int RolId { get; set; }

    public bool Activo { get; set; }
}
