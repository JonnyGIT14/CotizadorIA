namespace CotizadorIA.Models;

public static class EstadoCotizacion
{
    public const string Borrador = "Borrador";
    public const string PendienteAprobacion = "Pendiente de aprobación";
    public const string Aprobada = "Aprobada";
    public const string Rechazada = "Rechazada";
    public const string Enviada = "Enviada";
    public const string Aceptada = "Aceptada";
    public const string Cancelada = "Cancelada";
}

public enum AccionCotizacion
{
    EnviarARevision,
    Aprobar,
    Rechazar,
    MarcarEnviada,
    MarcarAceptada,
    Cancelar
}
