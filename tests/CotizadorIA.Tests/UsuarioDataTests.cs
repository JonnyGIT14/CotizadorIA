using System.ComponentModel.DataAnnotations;
using CotizadorIA.Data;
using CotizadorIA.Models;
using CotizadorIA.Services;
using Microsoft.EntityFrameworkCore;

namespace CotizadorIA.Tests;

public class UsuarioDataTests
{
    [Fact]
    public async Task ActualizarUsuario_NormalizaCorreoYConservaLaContrasena()
    {
        await using var context = CrearContexto();
        var rol = new Rol { Id = 1, Nombre = "Administrador", Activo = true };
        var usuario = new Usuario
        {
            Id = 1,
            Nombre = "Nombre",
            ApellidoPaterno = "Apellido",
            Email = "anterior@example.com",
            Password = "hash-existente",
            Rol = rol,
            RolId = rol.Id,
            FechaCreacion = DateTime.UtcNow.AddDays(-1),
            FechaModificacion = DateTime.UtcNow.AddDays(-1)
        };
        context.Add(usuario);
        await context.SaveChangesAsync();

        var data = new UsuarioData(context, new PasswordHashService());
        var actualizado = await data.ActualizarUsuario(1, new EditUsuarioViewModel
        {
            Id = 1,
            Nombre = "  Nuevo  ",
            ApellidoPaterno = " Apellido nuevo ",
            Email = "  NUEVO@EXAMPLE.COM ",
            RolId = rol.Id,
            Activo = false
        });

        Assert.NotNull(actualizado);
        Assert.Equal("Nuevo", actualizado.Nombre);
        Assert.Equal("nuevo@example.com", actualizado.Email);
        Assert.Equal("hash-existente", actualizado.Password);
        Assert.False(actualizado.Activo);
        Assert.True(actualizado.FechaModificacion > usuario.FechaCreacion);
    }

    [Fact]
    public async Task ActualizarUsuario_RechazaCorreoDeOtraCuenta()
    {
        await using var context = CrearContexto();
        var rol = new Rol { Id = 1, Nombre = "Administrador", Activo = true };
        context.AddRange(
            new Usuario
            {
                Id = 1,
                Nombre = "Primero",
                ApellidoPaterno = "Usuario",
                Email = "primero@example.com",
                Password = "hash-1",
                Rol = rol,
                RolId = rol.Id
            },
            new Usuario
            {
                Id = 2,
                Nombre = "Segundo",
                ApellidoPaterno = "Usuario",
                Email = "segundo@example.com",
                Password = "hash-2",
                Rol = rol,
                RolId = rol.Id
            });
        await context.SaveChangesAsync();

        var data = new UsuarioData(context, new PasswordHashService());
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            data.ActualizarUsuario(1, new EditUsuarioViewModel
            {
                Id = 1,
                Nombre = "Primero",
                ApellidoPaterno = "Usuario",
                Email = " SEGUNDO@example.com ",
                RolId = rol.Id,
                Activo = true
            }));

        Assert.Equal("Ya existe un usuario con ese correo electrónico.", ex.Message);
    }

    [Fact]
    public async Task ActualizarUsuario_HasheaLaNuevaContrasena()
    {
        await using var context = CrearContexto();
        var rol = new Rol { Id = 1, Nombre = "Administrador", Activo = true };
        var usuario = new Usuario
        {
            Id = 1,
            Nombre = "Nombre",
            ApellidoPaterno = "Apellido",
            Email = "usuario@example.com",
            Password = "hash-anterior",
            Rol = rol,
            RolId = rol.Id,
            IntentosFallidos = 3,
            BloqueadoHasta = DateTime.UtcNow.AddMinutes(10)
        };
        context.Add(usuario);
        await context.SaveChangesAsync();

        var passwordHashService = new PasswordHashService();
        var data = new UsuarioData(context, passwordHashService);
        const string nuevaPassword = "NuevaPassword1!";
        await data.ActualizarUsuario(1, new EditUsuarioViewModel
        {
            Id = 1,
            Nombre = "Nombre",
            ApellidoPaterno = "Apellido",
            Email = "usuario@example.com",
            NuevaPassword = nuevaPassword,
            RolId = rol.Id,
            Activo = true
        });

        Assert.NotEqual(nuevaPassword, usuario.Password);
        Assert.True(passwordHashService.Verify(nuevaPassword, usuario.Password));
        Assert.Equal(0, usuario.IntentosFallidos);
        Assert.Null(usuario.BloqueadoHasta);
    }

    [Fact]
    public async Task HashearContrasenasLegacy_ActualizaContrasenasEnTextoPlanoSinCambiarLaClave()
    {
        await using var context = CrearContexto();
        const string passwordLegacy = "LegacyPassword1!";
        var legacy = new Usuario
        {
            Id = 1,
            Nombre = "Legacy",
            ApellidoPaterno = "User",
            Email = "legacy@example.com",
            Password = passwordLegacy,
            Rol = new Rol { Id = 1, Nombre = "Administrador" },
            RolId = 1
        };
        var yaHasheado = new Usuario
        {
            Id = 2,
            Nombre = "Protected",
            ApellidoPaterno = "User",
            Email = "protected@example.com",
            Password = new PasswordHashService().Hash("ProtectedPassword1!"),
            Rol = legacy.Rol,
            RolId = 1
        };
        context.AddRange(legacy, yaHasheado);
        await context.SaveChangesAsync();

        var hashService = new PasswordHashService();
        var data = new UsuarioData(context, hashService);
        var actualizados = await data.HashearContrasenasLegacyAsync();

        Assert.Equal(1, actualizados);
        Assert.NotEqual(passwordLegacy, legacy.Password);
        Assert.True(hashService.Verify(passwordLegacy, legacy.Password));
        Assert.True(hashService.EstaHasheada(yaHasheado.Password));
    }

    [Fact]
    public void NuevaContrasenaPuedeQuedarVaciaPeroDebeCumplirLaPoliticaSiSeCaptura()
    {
        var model = new EditUsuarioViewModel
        {
            Nombre = "Nombre",
            ApellidoPaterno = "Apellido",
            Email = "usuario@example.com",
            RolId = 1,
            NuevaPassword = string.Empty
        };

        Assert.True(EsValido(model));

        model.NuevaPassword = "debil";
        Assert.False(EsValido(model));

        model.NuevaPassword = "NuevaPassword1!";
        Assert.True(EsValido(model));
    }

    private static ApplicationDbContext CrearContexto()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ApplicationDbContext(options);
    }

    private static bool EsValido(EditUsuarioViewModel model)
    {
        return Validator.TryValidateObject(
            model,
            new ValidationContext(model),
            new List<ValidationResult>(),
            validateAllProperties: true);
    }
}
