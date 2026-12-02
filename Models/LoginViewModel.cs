using System.ComponentModel.DataAnnotations;

namespace CotizadorIA.Models;

public class LoginViewModel
{
    [Required, EmailAddress, StringLength(254)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;
}