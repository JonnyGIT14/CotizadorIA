using CotizadorIA.Services;
using CotizadorIA.Models;
using System.ComponentModel.DataAnnotations;

namespace CotizadorIA.Tests;

public class PasswordHashServiceTests
{
    private readonly PasswordHashService _service = new();

    [Fact]
    public void Hash_GeneratesVerifiableHashThatDoesNotContainPassword()
    {
        const string password = "SecurePass123!";

        var hash = _service.Hash(password);

        Assert.StartsWith("PBKDF2-SHA256$100000$", hash);
        Assert.DoesNotContain(password, hash);
        Assert.True(_service.Verify(password, hash));
        Assert.False(_service.Verify("DifferentPass123!", hash));
    }

    [Fact]
    public void Hash_UsesDifferentSaltForEachPasswordHash()
    {
        const string password = "SecurePass123!";

        var firstHash = _service.Hash(password);
        var secondHash = _service.Hash(password);

        Assert.NotEqual(firstHash, secondHash);
        Assert.True(_service.Verify(password, firstHash));
        Assert.True(_service.Verify(password, secondHash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Hash_RejectsEmptyPassword(string password)
    {
        Assert.Throws<ArgumentException>(() => _service.Hash(password));
    }

    [Theory]
    [InlineData("")]
    [InlineData("legacy-password")]
    [InlineData("PBKDF2-SHA256$not-a-number$salt$hash")]
    [InlineData("PBKDF2-SHA256$1000$00$00")]
    public void Verify_RejectsInvalidOrUnsupportedHash(string hash)
    {
        Assert.False(_service.Verify("SecurePass123!", hash));
    }

    [Fact]
    public void CreateUserPassword_RequiresTwelveCharactersAndMixedCharacterTypes()
    {
        var model = new CreateUsuarioViewModel { Password = "SecurePass123!" };
        var results = new List<ValidationResult>();
        var context = new ValidationContext(model)
        {
            MemberName = nameof(model.Password)
        };

        var isValid = Validator.TryValidateProperty(model.Password, context, results);

        Assert.True(isValid);
        Assert.Empty(results);
    }

    [Theory]
    [InlineData("short")]
    [InlineData("alllowercase123!")]
    [InlineData("ALLUPPERCASE123!")]
    [InlineData("NoNumberHere!!")]
    [InlineData("NoSymbol12345")]
    public void CreateUserPassword_RejectsWeakPasswords(string password)
    {
        var model = new CreateUsuarioViewModel { Password = password };
        var results = new List<ValidationResult>();
        var context = new ValidationContext(model)
        {
            MemberName = nameof(model.Password)
        };

        var isValid = Validator.TryValidateProperty(model.Password, context, results);

        Assert.False(isValid);
        Assert.NotEmpty(results);
    }
}
