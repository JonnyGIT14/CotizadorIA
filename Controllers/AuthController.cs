using System.Security.Claims;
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
            ModelState.AddModelError(string.Empty, "Correo o contraseña incorrectos.");
            return View(model);
        }

        if (usuario.BloqueadoHasta.HasValue
            && usuario.BloqueadoHasta.Value > DateTime.UtcNow)
        {
            ModelState.AddModelError(
                string.Empty,
                $"La cuenta está bloqueada temporalmente hasta las {usuario.BloqueadoHasta.Value.ToLocalTime():HH:mm}.");
            return View(model);
        }

        var credencialesValidas = _passwordHashService.Verify(model.Password, usuario.Password);

        if (!credencialesValidas && _passwordHashService.EstaHasheada(usuario.Password) == false)
        {
            credencialesValidas = string.Equals(usuario.Password, model.Password, StringComparison.Ordinal);
        }

        if (!credencialesValidas)
        {
            usuario.IntentosFallidos++;
            if (usuario.IntentosFallidos >= 5)
            {
                usuario.BloqueadoHasta = DateTime.UtcNow.AddMinutes(15);
                usuario.IntentosFallidos = 0;
            }
            await _context.SaveChangesAsync(cancellationToken);

            ModelState.AddModelError(string.Empty, "Correo o contraseña incorrectos.");
            return View(model);
        }

        usuario.IntentosFallidos = 0;
        usuario.BloqueadoHasta = null;
        if (!_passwordHashService.EstaHasheada(usuario.Password))
        {
            usuario.Password = _passwordHashService.Hash(model.Password);
        }
        await _context.SaveChangesAsync(cancellationToken);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, usuario.Id.ToString()),
            new(ClaimTypes.Name, usuario.Email),
            new(ClaimTypes.GivenName, usuario.Nombre),
            new(ClaimTypes.Role, usuario.Rol.Nombre)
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
