namespace CotizadorIA.Models;

public static class InputValidationPatterns
{
    public const string LetrasYEspacios = @"^[A-Za-zÀ-ÖØ-öø-ÿ\u0300-\u036f ]+$";
    public const string TextoLibre = @"^[A-Za-zÀ-ÖØ-öø-ÿ\u0300-\u036f0-9 /#.,:()-]+$";
    public const string NombreComercial = @"^[A-Za-zÀ-ÖØ-öø-ÿ\u0300-\u036f0-9 &/#.,:()-]+$";
    public const string CodigoAlfanumerico = @"^[A-Za-z0-9_-]+$";
    public const string Telefono = @"^(?=.*[0-9])\+?[0-9 ()-]+$";
    public const string PasswordSeguro = @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[!@#$%.])[A-Za-z0-9!@#$%.]{12,}$";
}
