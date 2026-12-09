using System.Security.Claims;
using System.Globalization;
using CotizadorIA.Data;
using CotizadorIA.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using CotizadorIA.Services;

namespace CotizadorIA.Controllers;

public class AuthController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly PasswordHashService _passwordHashService;

    public AuthController(ApplicationDbContext context, PasswordHashService passwordHashService)
    {
        _context = context;
        _passwordHashService = passwordHashService;
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult Login()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Dashboard");
        }

        return View(new LoginViewModel());
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var email = model.Email.Trim();
        var usuario = await _context.Usuarios
            .Include(x => x.Rol)
            .FirstOrDefaultAsync(
                x => x.Email == email && x.Activo,
                cancellationToken);

        if (usuario is null || !usuario.Rol.Activo)
        {
            ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
            return View(model);
        }

        if (usuario.BloqueadoHasta.HasValue
            && usuario.BloqueadoHasta.Value > DateTime.UtcNow)
        {
            ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
            return View(model);
        }

        var credencialesValidas = _passwordHashService.EstaHasheada(usuario.Password)
            && _passwordHashService.Verify(model.Password, usuario.Password);

        if (!credencialesValidas)
        {
            usuario.IntentosFallidos++;
            if (usuario.IntentosFallidos >= 5)
            {
                usuario.BloqueadoHasta = DateTime.UtcNow.AddMinutes(15);
                usuario.IntentosFallidos = 0;
            }
            await _context.SaveChangesAsync(cancellationToken);

            ModelState.AddModelError(string.Empty, "Usuario o contraseña incorrectos.");
            return View(model);
        }

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        var culture = UserPreferenceCookies.NormalizeCulture(usuario.IdiomaPreferido)
            ?? UserPreferenceCookies.NormalizeCulture(UserPreferenceCookies.ReadCulture(Request))
            ?? "es-MX";
        var theme = UserPreferenceCookies.NormalizeTheme(usuario.TemaPreferido)
            ?? UserPreferenceCookies.NormalizeTheme(UserPreferenceCookies.ReadTheme(Request))
            ?? "system";
        usuario.IdiomaPreferido ??= culture;
        usuario.TemaPreferido ??= theme == "system" ? null : theme;
        usuario.FechaUltimoAcceso = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
        UserPreferenceCookies.WriteCulture(Response, culture, Request.IsHttps);
        UserPreferenceCookies.WriteTheme(Response, theme, Request.IsHttps);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Email),
            new(ClaimTypes.GivenName, usuario.Nombre),
            new(ClaimTypes.Role, usuario.Rol.Nombre),
            new(
                CurrentUserCookieEvents.UserModificationClaimType,
                usuario.FechaModificacion.Ticks.ToString(CultureInfo.InvariantCulture)),
            new(
                CurrentUserCookieEvents.RoleModificationClaimType,
                usuario.Rol.FechaModificacion.Ticks.ToString(CultureInfo.InvariantCulture))
        };
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity));

        return RedirectToAction("Index", "Dashboard");
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    [HttpGet]
    public IActionResult AccessDenied()
    {
        return View();
    }
}
