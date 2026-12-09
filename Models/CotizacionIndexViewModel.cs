namespace CotizadorIA.Models;

public class CotizacionIndexViewModel
{
    public IReadOnlyList<CotizacionLineaListadoViewModel> Lineas { get; init; } =
        Array.Empty<CotizacionLineaListadoViewModel>();
    public IReadOnlyList<UsuarioCotizacionFiltroViewModel> Usuarios { get; init; } =
        Array.Empty<UsuarioCotizacionFiltroViewModel>();
    public IReadOnlyList<string> Zonas { get; init; } = ZonaCatalogo.Disponibles;
    public IReadOnlyList<string> CultivosDisponibles { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> ClientesDisponibles { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> SkusDisponibles { get; init; } = Array.Empty<string>();
    public string? BusquedaUsuario { get; init; }
    public string? BusquedaSku { get; init; }
    public string? BusquedaCultivo { get; init; }
    public string? BusquedaCliente { get; init; }
    public string? ZonaSeleccionada { get; init; }
    public DateTime? FechaDesde { get; init; }
    public DateTime? FechaHasta { get; init; }
    public int UsuariosCoincidentes { get; init; }
    public bool MostrarFiltroUsuarios { get; init; }
    public bool PuedeExportarExcel { get; init; }
}

public class CotizacionLineaListadoViewModel
{
    public string Folio { get; init; } = string.Empty;
    public string Zona { get; init; } = string.Empty;
    public string Cliente { get; init; } = string.Empty;
    public string Vendedor { get; init; } = string.Empty;
    public DateTime Fecha { get; init; }
    public string Cultivo { get; init; } = string.Empty;
    public string GrupoCultivo { get; init; } = string.Empty;
    public string FamiliaProducto { get; init; } = string.Empty;
    public string Sku { get; init; } = string.Empty;
    public string Descripcion { get; init; } = string.Empty;
    public decimal Cantidad { get; init; }
    public decimal PrecioUnitario { get; init; }
    public decimal Descuento { get; init; }
    public decimal Total { get; init; }
    public int CotizacionId { get; init; }
    public DateTime FechaCreacion { get; init; }
    public int DetalleId { get; init; }
}

public class UsuarioCotizacionFiltroViewModel
{
    public int Id { get; init; }
    public string NombreCompleto { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
}
