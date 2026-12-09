using System.Security.Claims;
using System.Globalization;
using CotizadorIA.Data;
using CotizadorIA.Models;
using CotizadorIA.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CotizadorIA.Tests;

public class CurrentUserCookieEventsTests
{
    private static readonly DateTime UserModifiedAt = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime RoleModifiedAt = new(2026, 12, 1, 13, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task ValidatePrincipal_RejectsInactiveAccount()
    {
        await using var context = CrearContexto();
        await AgregarUsuarioAsync(context, activo: false, "Ejecutivo Comercial");
        var validationContext = CrearContextoCookie("Ejecutivo Comercial");

        await new CurrentUserCookieEvents(context).ValidatePrincipal(validationContext);

        Assert.Null(validationContext.Principal);
    }

    [Fact]
    public async Task ValidatePrincipal_RejectsCookieWithStaleRole()
    {
        await using var context = CrearContexto();
        await AgregarUsuarioAsync(context, activo: true, "Ejecutivo Comercial");
        var validationContext = CrearContextoCookie("Administrador");

        await new CurrentUserCookieEvents(context).ValidatePrincipal(validationContext);

        Assert.Null(validationContext.Principal);
    }

    [Fact]
    public async Task ValidatePrincipal_RejectsRoleDisabledSinceSignIn()
    {
        await using var context = CrearContexto();
        await AgregarUsuarioAsync(context, activo: true, "Administrador", rolActivo: false);
        var validationContext = CrearContextoCookie("Administrador");

        await new CurrentUserCookieEvents(context).ValidatePrincipal(validationContext);

        Assert.Null(validationContext.Principal);
    }

    [Fact]
    public async Task ValidatePrincipal_RejectsCookieIssuedBeforeAccountWasModified()
    {
        await using var context = CrearContexto();
        await AgregarUsuarioAsync(context, activo: true, "Administrador");
        var validationContext = CrearContextoCookie(
            "Administrador",
            userModifiedAt: UserModifiedAt.AddMinutes(-1));

        await new CurrentUserCookieEvents(context).ValidatePrincipal(validationContext);

        Assert.Null(validationContext.Principal);
    }

    [Fact]
    public async Task ValidatePrincipal_AcceptsCurrentActiveAccountAndRole()
    {
        await using var context = CrearContexto();
        await AgregarUsuarioAsync(context, activo: true, "Administrador");
        var validationContext = CrearContextoCookie("Administrador");

        await new CurrentUserCookieEvents(context).ValidatePrincipal(validationContext);

        Assert.NotNull(validationContext.Principal);
    }

    private static ApplicationDbContext CrearContexto()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task AgregarUsuarioAsync(
        ApplicationDbContext context,
        bool activo,
        string nombreRol,
        bool rolActivo = true)
    {
        var rol = new Rol { Id = 1, Nombre = nombreRol, Activo = rolActivo };
        context.Add(new Usuario
        {
            Id = 1,
            Nombre = "Test",
            ApellidoPaterno = "User",
            Email = "test@example.com",
            Password = "hash",
            Activo = activo,
            FechaModificacion = UserModifiedAt,
            Rol = rol,
            RolId = rol.Id
        });
        rol.FechaModificacion = RoleModifiedAt;
        await context.SaveChangesAsync();
    }

    private static CookieValidatePrincipalContext CrearContextoCookie(
        string role,
        DateTime? userModifiedAt = null)
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, "1"),
                new Claim(ClaimTypes.Role, role),
                new Claim(
                    CurrentUserCookieEvents.UserModificationClaimType,
                    (userModifiedAt ?? UserModifiedAt).Ticks.ToString(CultureInfo.InvariantCulture)),
                new Claim(
                    CurrentUserCookieEvents.RoleModificationClaimType,
                    RoleModifiedAt.Ticks.ToString(CultureInfo.InvariantCulture))
            },
            CookieAuthenticationDefaults.AuthenticationScheme));
        var scheme = new AuthenticationScheme(
            CookieAuthenticationDefaults.AuthenticationScheme,
            CookieAuthenticationDefaults.AuthenticationScheme,
            typeof(CookieAuthenticationHandler));
        var ticket = new AuthenticationTicket(
            principal,
            new AuthenticationProperties(),
            scheme.Name);

        return new CookieValidatePrincipalContext(
            new DefaultHttpContext(),
            scheme,
            new CookieAuthenticationOptions(),
            ticket);
    }
}
