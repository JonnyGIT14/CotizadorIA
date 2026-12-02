using System.ComponentModel.DataAnnotations;

namespace CotizadorIA.Models;

public class CultivoFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Captura el nombre del cultivo.")]
    [StringLength(100)]
    [RegularExpression(
        InputValidationPatterns.LetrasYEspacios,
        ErrorMessage = "El cultivo solo puede incluir letras y espacios.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Captura el grupo del cultivo.")]
    [StringLength(100)]
    [RegularExpression(
        InputValidationPatterns.LetrasYEspacios,
        ErrorMessage = "El grupo solo puede incluir letras y espacios.")]
    public string Grupo { get; set; } = string.Empty;

    public bool Activo { get; set; } = true;
}
