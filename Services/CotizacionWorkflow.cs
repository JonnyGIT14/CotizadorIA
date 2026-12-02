using CotizadorIA.Models;

namespace CotizadorIA.Services;

public sealed class CotizacionWorkflow
{
    public bool PuedeVer(
        Cotizacion cotizacion,
        int usuarioId,
        bool esAdministrador,
        bool esGerente)
    {
        return esAdministrador || esGerente || cotizacion.UsuarioId == usuarioId;
    }

    public bool TryObtenerEstadoSiguiente(
        Cotizacion cotizacion,
        AccionCotizacion accion,
        int usuarioId,
        bool esAdministrador,
        bool esGerente,
        out string estadoSiguiente)
    {
        var puedeGestionar = esAdministrador || esGerente;
        var esPropietario = cotizacion.UsuarioId == usuarioId;
        var transicion = (cotizacion.Estado, accion) switch
        {
            (EstadoCotizacion.Borrador, AccionCotizacion.EnviarARevision)
                when esPropietario || puedeGestionar => EstadoCotizacion.PendienteAprobacion,
            (EstadoCotizacion.PendienteAprobacion, AccionCotizacion.Aprobar)
                when puedeGestionar => EstadoCotizacion.Aprobada,
            (EstadoCotizacion.PendienteAprobacion, AccionCotizacion.Rechazar)
                when puedeGestionar => EstadoCotizacion.Rechazada,
            (EstadoCotizacion.Aprobada, AccionCotizacion.MarcarEnviada)
                when esPropietario || puedeGestionar => EstadoCotizacion.Enviada,
            (EstadoCotizacion.Enviada, AccionCotizacion.MarcarAceptada)
                when esPropietario || puedeGestionar => EstadoCotizacion.Aceptada,
            (EstadoCotizacion.Borrador or EstadoCotizacion.PendienteAprobacion
                or EstadoCotizacion.Aprobada or EstadoCotizacion.Enviada, AccionCotizacion.Cancelar)
                when esPropietario || puedeGestionar => EstadoCotizacion.Cancelada,
            _ => null
        };

        estadoSiguiente = transicion ?? cotizacion.Estado;
        return transicion is not null;
    }
}
