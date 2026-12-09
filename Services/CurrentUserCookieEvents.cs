using System.Security.Claims;
using System.Globalization;
using CotizadorIA.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

namespace CotizadorIA.Services;

public sealed class CurrentUserCookieEvents : CookieAuthenticationEvents
{
    public const string UserModificationClaimType = "urn:cotizadoria:user-modified-ticks";
    public const string RoleModificationClaimType = "urn:cotizadoria:role-modified-ticks";

    private readonly ApplicationDbContext _context;

    public CurrentUserCookieEvents(ApplicationDbContext context)
    {
        _context = context;
    }

    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        if (principal is null)
        {
            context.RejectPrincipal();
            return;
        }

        var identity = principal.Identity as ClaimsIdentity;
        if (identity is null
            || !int.TryParse(
                identity.FindFirst(ClaimTypes.NameIdentifier)?.Value,
                out var userId))
        {
            context.RejectPrincipal();
            return;
        }

        var usuario = await _context.Usuarios
            .AsNoTracking()
            .Where(x => x.Id == userId)
            .Select(x => new
            {
                x.Activo,
                x.FechaModificacion,
                RolActivo = x.Rol.Activo,
                NombreRol = x.Rol.Nombre,
                FechaModificacionRol = x.Rol.FechaModificacion
            })
            .SingleOrDefaultAsync(context.HttpContext.RequestAborted);

        if (usuario is null || !usuario.Activo || !usuario.RolActivo)
        {
            context.RejectPrincipal();
            return;
        }

        if (!long.TryParse(
                identity.FindFirst(UserModificationClaimType)?.Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var fechaModificacionUsuario)
            || fechaModificacionUsuario != usuario.FechaModificacion.Ticks
            || !long.TryParse(
                identity.FindFirst(RoleModificationClaimType)?.Value,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var fechaModificacionRol)
            || fechaModificacionRol != usuario.FechaModificacionRol.Ticks)
        {
            context.RejectPrincipal();
            return;
        }

        var claimsRol = identity.FindAll(identity.RoleClaimType).ToArray();
        if (claimsRol.Length != 1 || claimsRol[0].Value != usuario.NombreRol)
        {
            context.RejectPrincipal();
            return;
        }
    }
}
