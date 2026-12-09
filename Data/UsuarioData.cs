using Microsoft.EntityFrameworkCore;
using CotizadorIA.Models;
using CotizadorIA.Services;
using System.Security.Cryptography;

namespace CotizadorIA.Data;

public class UsuarioData
{
    private readonly ApplicationDbContext _context;
    private readonly PasswordHashService _passwordHashService;
    
    public UsuarioData(ApplicationDbContext context, PasswordHashService passwordHashService)
    {
        _context = context;
        _passwordHashService = passwordHashService;
    }

    //Create un nuevo usuario a la base de datos
    public  async Task<Usuario> CreateUsuario( CreateUsuarioViewModel usuario)
    {
       var email = usuario.Email.Trim().ToLowerInvariant();
       if (await _context.Usuarios.AnyAsync(x => x.Email.ToLower() == email))
       {
           throw new InvalidOperationException("Ya existe un usuario con ese correo electrónico.");
       }

       var rolActivo = await _context.Rol.AnyAsync(x => x.Id == usuario.RolId && x.Activo);
       if (!rolActivo)
       {
           throw new InvalidOperationException("El rol seleccionado no está disponible.");
       }

       var User = new Usuario
        {
            Nombre = usuario.Nombre,
            ApellidoPaterno = usuario.ApellidoPaterno,
            ApellidoMaterno = usuario.ApellidoMaterno,
            Email = email,
            Password = _passwordHashService.Hash(usuario.Password),
            RolId = usuario.RolId,
            Activo = true,
            FechaCreacion = DateTime.UtcNow,
            FechaModificacion = DateTime.UtcNow
        };

        _context.Usuarios.Add(User);
        await _context.SaveChangesAsync();
        return User;
    }

    public async Task<List<Usuario>> ObtenerUsuarios(CancellationToken cancellationToken = default)
    {
        return await _context.Usuarios
            .Include(x => x.Rol)
            .OrderBy(x => x.Nombre)
            .ThenBy(x => x.ApellidoPaterno)
            .ToListAsync(cancellationToken);
    }

    public async Task<int> HashearContrasenasLegacyAsync(CancellationToken cancellationToken = default)
    {
        var usuariosLegacy = await _context.Usuarios
            .Where(x => !x.Password.StartsWith("PBKDF2-SHA256$"))
            .ToListAsync(cancellationToken);

        foreach (var usuario in usuariosLegacy)
        {
            var password = string.IsNullOrWhiteSpace(usuario.Password)
                ? Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
                : usuario.Password;
            usuario.Password = _passwordHashService.Hash(password);
        }

        if (usuariosLegacy.Count > 0)
        {
            await _context.SaveChangesAsync(cancellationToken);
        }

        return usuariosLegacy.Count;
    }

    public async Task<Usuario?> ObtenerUsuario(int id, CancellationToken cancellationToken = default)
    {
        return await _context.Usuarios
            .Include(x => x.Rol)
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
    }

    public async Task<Usuario?> ActualizarUsuario(
        int id,
        EditUsuarioViewModel model,
        CancellationToken cancellationToken = default)
    {
        var usuario = await _context.Usuarios
            .FirstOrDefaultAsync(x => x.Id == id, cancellationToken);
        if (usuario is null)
        {
            return null;
        }

        var email = model.Email.Trim().ToLowerInvariant();
        if (await _context.Usuarios.AnyAsync(
                x => x.Id != id && x.Email.ToLower() == email,
                cancellationToken))
        {
            throw new InvalidOperationException("Ya existe un usuario con ese correo electrónico.");
        }

        if (usuario.RolId != model.RolId
            && !await _context.Rol.AnyAsync(
                x => x.Id == model.RolId && x.Activo,
                cancellationToken))
        {
            throw new InvalidOperationException("El rol seleccionado no está disponible.");
        }

        usuario.Nombre = model.Nombre.Trim();
        usuario.ApellidoPaterno = model.ApellidoPaterno.Trim();
        usuario.ApellidoMaterno = string.IsNullOrWhiteSpace(model.ApellidoMaterno)
            ? null
            : model.ApellidoMaterno.Trim();
        usuario.Email = email;
        usuario.RolId = model.RolId;
        usuario.Activo = model.Activo;
        if (!string.IsNullOrEmpty(model.NuevaPassword))
        {
            usuario.Password = _passwordHashService.Hash(model.NuevaPassword);
            usuario.IntentosFallidos = 0;
            usuario.BloqueadoHasta = null;
        }
        usuario.FechaModificacion = DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);
        return usuario;
    }

}