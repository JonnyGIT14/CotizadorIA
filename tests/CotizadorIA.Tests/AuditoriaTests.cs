using CotizadorIA.Data;
using CotizadorIA.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace CotizadorIA.Tests;

public class AuditoriaTests
{
    [Fact]
    public async Task SaveChangesAsync_AddsAuditForEntityChange()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;

        await using var context = new ApplicationDbContext(options, new HttpContextAccessor());
        context.Rol.Add(new Rol { Nombre = "Analista", Descripcion = "Rol de pruebas" });

        await context.SaveChangesAsync();

        var audit = await context.Auditorias.SingleAsync();
        Assert.Equal("Sistema", audit.Usuario);
        Assert.Equal("Crear", audit.Accion);
        Assert.Equal(nameof(Rol), audit.Entidad);
        Assert.NotNull(audit.Detalles);
        Assert.Contains(nameof(Rol.Nombre), audit.Detalles);
    }
}
