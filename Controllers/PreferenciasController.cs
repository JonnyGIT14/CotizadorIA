using System.Security.Claims;
using CotizadorIA.Data;
using CotizadorIA.Models;
using CotizadorIA.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CotizadorIA.Controllers;

public class PreferenciasController : Controller
{
    private readonly ApplicationDbContext _context;

    public PreferenciasController(ApplicationDbContext context)
    {
        _context = context;
    }

    [Authorize]
    [HttpGet]
    public async Task<IActionResult> Perfil(CancellationToken cancellationToken)
    {
        if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Challenge();
        }

        var usuario = await _context.Usuarios
            .AsNoTracking()
            .Include(x => x.Rol)
            .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
        if (usuario is null)
        {
            return Challenge();
        }

        var culture = UserPreferenceCookies.NormalizeCulture(usuario.IdiomaPreferido)
            ?? UserPreferenceCookies.NormalizeCulture(UserPreferenceCookies.ReadCulture(Request))
            ?? "es-MX";
        var theme = UserPreferenceCookies.NormalizeTheme(usuario.TemaPreferido)
            ?? UserPreferenceCookies.NormalizeTheme(UserPreferenceCookies.ReadTheme(Request))
            ?? "system";
        return View(new PerfilViewModel
        {
            NombreCompleto = string.Join(
                " ",
                new[] { usuario.Nombre, usuario.ApellidoPaterno, usuario.ApellidoMaterno }
                    .Where(part => !string.IsNullOrWhiteSpace(part))),
            Usuario = usuario.Email,
            Email = usuario.Email,
            Rol = usuario.Rol.Nombre,
            FechaCreacion = usuario.FechaCreacion,
            FechaUltimoAcceso = usuario.FechaUltimoAcceso,
            IdiomaPreferido = culture,
            TemaPreferido = theme
        });
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Idioma(
        string culture,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        var normalizedCulture = UserPreferenceCookies.NormalizeCulture(culture);
        if (normalizedCulture is null)
        {
            return BadRequest();
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                return Challenge();
            }

            var usuario = await _context.Usuarios
                .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
            if (usuario is null)
            {
                return Challenge();
            }

            usuario.IdiomaPreferido = normalizedCulture;
            await _context.SaveChangesAsync(cancellationToken);
        }

        UserPreferenceCookies.WriteCulture(Response, normalizedCulture, Request.IsHttps);
        return RedirectToLocal(returnUrl);
    }

    [AllowAnonymous]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Tema(
        string theme,
        string? returnUrl,
        CancellationToken cancellationToken)
    {
        var normalizedTheme = UserPreferenceCookies.NormalizeTheme(theme);
        if (normalizedTheme is null)
        {
            return BadRequest();
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            if (!int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
            {
                return Challenge();
            }

            var usuario = await _context.Usuarios
                .SingleOrDefaultAsync(x => x.Id == userId, cancellationToken);
            if (usuario is null)
            {
                return Challenge();
            }

            usuario.TemaPreferido = normalizedTheme == "system" ? null : normalizedTheme;
            await _context.SaveChangesAsync(cancellationToken);
        }

        UserPreferenceCookies.WriteTheme(Response, normalizedTheme, Request.IsHttps);
        return RedirectToLocal(returnUrl);
    }

    private IActionResult RedirectToLocal(string? returnUrl)
    {
        return Url.IsLocalUrl(returnUrl)
            ? LocalRedirect(returnUrl!)
            : RedirectToAction("Login", "Auth");
    }
}
