using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using CotizadorIA.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;

namespace CotizadorIA.Data;

public class ApplicationDbContext : DbContext
{
    private readonly IHttpContextAccessor? _httpContextAccessor;

    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : this(options, null)
    {
    }

    [ActivatorUtilitiesConstructor]
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options,
        IHttpContextAccessor? httpContextAccessor)
        : base(options)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public DbSet<Producto> Productos { get; set; }

    public DbSet<Cliente> Clientes { get; set; }

    public DbSet<Rol> Rol { get; set; }
    public DbSet<Usuario> Usuarios { get; set; }
    public DbSet<FamiliaProducto> FamiliasProducto => Set<FamiliaProducto>();
    public DbSet<SubfamiliaProducto> SubfamiliasProducto => Set<SubfamiliaProducto>();
    public DbSet<GrupoCultivo> GruposCultivo => Set<GrupoCultivo>();
    public DbSet<Cultivo> Cultivos => Set<Cultivo>();
    public DbSet<Cotizacion> Cotizaciones => Set<Cotizacion>();
    public DbSet<CotizacionDetalle> CotizacionesDetalle => Set<CotizacionDetalle>();
    public DbSet<Auditoria> Auditorias => Set<Auditoria>();
    public DbSet<ImportacionPerfil> ImportacionPerfiles => Set<ImportacionPerfil>();
    public DbSet<ImportacionCarga> Importaciones => Set<ImportacionCarga>();
    public DbSet<ImportacionFila> ImportacionFilas => Set<ImportacionFila>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyCatalogoConfigurations();

        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.Property(x => x.Password).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(254).IsRequired();
            entity.Property(x => x.IdiomaPreferido).HasMaxLength(10);
            entity.Property(x => x.TemaPreferido).HasMaxLength(10);
            entity.HasIndex(x => x.Email).IsUnique();
        });

        modelBuilder.Entity<Auditoria>(entity =>
        {
            entity.ToTable("Auditorias");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Usuario).HasMaxLength(254).IsRequired();
            entity.Property(x => x.Accion).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Entidad).HasMaxLength(100).IsRequired();
            entity.Property(x => x.EntidadId).HasMaxLength(100);
            entity.Property(x => x.DireccionIp).HasMaxLength(45);
        });

        modelBuilder.Entity<ImportacionPerfil>(entity =>
        {
            entity.ToTable("ImportacionPerfiles");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Usuario).HasMaxLength(254).IsRequired();
            entity.Property(x => x.Entidad).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Nombre).HasMaxLength(100).IsRequired();
            entity.Property(x => x.MapeoJson).IsRequired();
            entity.HasIndex(x => new { x.Usuario, x.Entidad, x.Nombre }).IsUnique();
        });

        modelBuilder.Entity<ImportacionCarga>(entity =>
        {
            entity.ToTable("Importaciones");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Usuario).HasMaxLength(254).IsRequired();
            entity.Property(x => x.Entidad).HasMaxLength(20).IsRequired();
            entity.Property(x => x.NombreArchivo).HasMaxLength(255).IsRequired();
            entity.Property(x => x.ColumnasJson).IsRequired();
            entity.Property(x => x.MapeoJson).IsRequired();
        });

        modelBuilder.Entity<ImportacionFila>(entity =>
        {
            entity.ToTable("ImportacionFilas");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.DatosJson).IsRequired();
            entity.Property(x => x.DatosOrigenJson).IsRequired();
            entity.Property(x => x.Estado).HasMaxLength(20).IsRequired();
            entity.Property(x => x.ErrorJson);
            entity.HasIndex(x => new { x.ImportacionCargaId, x.NumeroFila }).IsUnique();
            entity.HasOne(x => x.Importacion)
                .WithMany(x => x.Filas)
                .HasForeignKey(x => x.ImportacionCargaId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        AgregarAuditoria();
        return await base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AgregarAuditoria();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    private void AgregarAuditoria()
    {
        var cambios = ChangeTracker
            .Entries()
            .Where(x => x.Entity is not Auditoria
                && x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        if (cambios.Count == 0)
        {
            return;
        }

        var contexto = _httpContextAccessor?.HttpContext;
        var usuario = contexto?.User.Identity?.IsAuthenticated == true
            ? contexto.User.Identity.Name ?? "Desconocido"
            : "Sistema";

        foreach (var cambio in cambios)
        {
            var accion = cambio.State switch
            {
                EntityState.Added => "Crear",
                EntityState.Modified => "Modificar",
                EntityState.Deleted => "Eliminar",
                _ => "Desconocida"
            };

            var propiedades = cambio.Metadata.GetProperties()
                .Where(x => cambio.State == EntityState.Added
                    || cambio.State == EntityState.Deleted
                    || cambio.Property(x.Name).IsModified)
                .Select(x => x.Name)
                .Distinct()
                .ToList();

            Auditorias.Add(new Auditoria
            {
                Usuario = usuario,
                Accion = accion,
                Entidad = cambio.Metadata.ClrType.Name,
                EntidadId = ObtenerEntidadId(cambio),
                Detalles = propiedades.Count > 0
                    ? string.Join(", ", propiedades)
                    : null,
                DireccionIp = contexto?.Connection.RemoteIpAddress?.ToString()
            });
        }
    }

    private static string? ObtenerEntidadId(EntityEntry cambio)
    {
        var claves = cambio.Metadata.FindPrimaryKey();
        if (claves is null)
        {
            return null;
        }

        var valores = claves.Properties
            .Select(x => cambio.Property(x.Name).CurrentValue?.ToString())
            .Where(x => !string.IsNullOrWhiteSpace(x));

        return string.Join("-", valores);
    }
}