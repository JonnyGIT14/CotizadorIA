using System.Security.Cryptography;
using CotizadorIA.Models;

namespace CotizadorIA.Services;

public sealed class PasswordHashService
{
    private const int Iteraciones = 100_000;
    private const int TamanoSalt = 16;
    private const int TamanoHash = 32;

    public string Hash(string password)
    {
        if (string.IsNullOrWhiteSpace(password))
        {
            throw new ArgumentException("La contraseña no puede estar vacía.", nameof(password));
        }

        var salt = RandomNumberGenerator.GetBytes(TamanoSalt);
        var hash = Rfc2898DeriveBytes.Pbkdf2(
            password,
            salt,
            Iteraciones,
            HashAlgorithmName.SHA256,
            TamanoHash);

        return $"PBKDF2-SHA256${Iteraciones}${Convert.ToHexString(salt)}${Convert.ToHexString(hash)}";
    }

    public bool Verify(string password, string passwordHash)
    {
        if (string.IsNullOrWhiteSpace(password)
            || string.IsNullOrWhiteSpace(passwordHash)
            || !passwordHash.StartsWith("PBKDF2-SHA256$", StringComparison.Ordinal))
        {
            return false;
        }

        var partes = passwordHash.Split('$');
        if (partes.Length != 4
            || !int.TryParse(partes[1], out var iteraciones)
            || iteraciones < Iteraciones)
        {
            return false;
        }

        try
        {
            var salt = Convert.FromHexString(partes[2]);
            var hashEsperado = Convert.FromHexString(partes[3]);
            var hashReal = Rfc2898DeriveBytes.Pbkdf2(
                password,
                salt,
                iteraciones,
                HashAlgorithmName.SHA256,
                hashEsperado.Length);

            return CryptographicOperations.FixedTimeEquals(hashReal, hashEsperado);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    public bool EstaHasheada(string passwordHash)
    {
        return passwordHash.StartsWith("PBKDF2-SHA256$", StringComparison.Ordinal);
    }
}
