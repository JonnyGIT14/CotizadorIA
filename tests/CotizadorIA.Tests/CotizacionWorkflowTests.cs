using CotizadorIA.Models;
using CotizadorIA.Services;

namespace CotizadorIA.Tests;

public class CotizacionWorkflowTests
{
    private readonly CotizacionWorkflow _workflow = new();

    [Fact]
    public void PuedeVer_RestrictsExecutiveToOwnedQuotes()
    {
        var cotizacion = new Cotizacion { UsuarioId = 7 };

        Assert.True(_workflow.PuedeVer(cotizacion, 7, false, false));
        Assert.False(_workflow.PuedeVer(cotizacion, 8, false, false));
        Assert.True(_workflow.PuedeVer(cotizacion, 8, false, true));
        Assert.True(_workflow.PuedeVer(cotizacion, 8, true, false));
    }

    [Fact]
    public void TryObtenerEstadoSiguiente_RequiresOwnerToSubmitAndManagerToApprove()
    {
        var cotizacion = new Cotizacion
        {
            UsuarioId = 7,
            Estado = EstadoCotizacion.Borrador
        };

        Assert.False(_workflow.TryObtenerEstadoSiguiente(
            cotizacion,
            AccionCotizacion.EnviarARevision,
            8,
            false,
            false,
            out _));
        Assert.True(_workflow.TryObtenerEstadoSiguiente(
            cotizacion,
            AccionCotizacion.EnviarARevision,
            7,
            false,
            false,
            out var estadoPendiente));
        Assert.Equal(EstadoCotizacion.PendienteAprobacion, estadoPendiente);

        cotizacion.Estado = estadoPendiente;
        Assert.False(_workflow.TryObtenerEstadoSiguiente(
            cotizacion,
            AccionCotizacion.Aprobar,
            7,
            false,
            false,
            out _));
        Assert.True(_workflow.TryObtenerEstadoSiguiente(
            cotizacion,
            AccionCotizacion.Aprobar,
            8,
            false,
            true,
            out var estadoAprobado));
        Assert.Equal(EstadoCotizacion.Aprobada, estadoAprobado);
    }

    [Fact]
    public void TryObtenerEstadoSiguiente_AllowsSendingAndAcceptanceInOrder()
    {
        var cotizacion = new Cotizacion
        {
            UsuarioId = 7,
            Estado = EstadoCotizacion.Aprobada
        };

        Assert.False(_workflow.TryObtenerEstadoSiguiente(
            cotizacion,
            AccionCotizacion.MarcarAceptada,
            7,
            false,
            false,
            out _));
        Assert.True(_workflow.TryObtenerEstadoSiguiente(
            cotizacion,
            AccionCotizacion.MarcarEnviada,
            7,
            false,
            false,
            out var estadoEnviada));
        Assert.Equal(EstadoCotizacion.Enviada, estadoEnviada);

        cotizacion.Estado = estadoEnviada;
        Assert.True(_workflow.TryObtenerEstadoSiguiente(
            cotizacion,
            AccionCotizacion.MarcarAceptada,
            7,
            false,
            false,
            out var estadoAceptada));
        Assert.Equal(EstadoCotizacion.Aceptada, estadoAceptada);
        cotizacion.Estado = estadoAceptada;
        Assert.False(_workflow.TryObtenerEstadoSiguiente(
            cotizacion,
            AccionCotizacion.Cancelar,
            7,
            false,
            false,
            out _));
    }

    [Fact]
    public void TryObtenerEstadoSiguiente_AllowsManagerToCancelAnotherUsersDraft()
    {
        var cotizacion = new Cotizacion
        {
            UsuarioId = 7,
            Estado = EstadoCotizacion.Borrador
        };

        Assert.True(_workflow.TryObtenerEstadoSiguiente(
            cotizacion,
            AccionCotizacion.Cancelar,
            8,
            false,
            true,
            out var estado));
        Assert.Equal(EstadoCotizacion.Cancelada, estado);
    }
}
