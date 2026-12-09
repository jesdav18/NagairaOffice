using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public sealed class DecisionEstado
{
    private DecisionEstado()
    {
    }

    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public Guid ConversacionId { get; private set; }
    public Guid EjecucionId { get; private set; }
    public Guid MensajeRespuestaId { get; private set; }
    public Guid? SolicitudId { get; private set; }
    public Guid? TareaId { get; private set; }
    public long? VersionSolicitud { get; private set; }
    public long? VersionTarea { get; private set; }
    public string Propuesta { get; private set; } = string.Empty;
    public string Decision { get; private set; } = string.Empty;
    public string Estado { get; private set; } = string.Empty;
    public string? Motivo { get; private set; }
    public DateTimeOffset FechaCreacion { get; private set; }
    public DateTimeOffset? FechaConfirmacion { get; private set; }

    public static DecisionEstado Preparar(Guid oficina, Guid conversacion, Guid ejecucion,
        Guid respuesta, Guid? solicitud, Guid? tarea, long? versionSolicitud, long? versionTarea,
        string propuesta, string decision, DateTimeOffset ahora)
    {
        ReglasRegistro.Identificador(respuesta, nameof(respuesta));
        ReglasRegistro.Texto(propuesta, nameof(propuesta));
        ReglasRegistro.Texto(decision, nameof(decision));
        return new DecisionEstado
        {
            Id = Guid.NewGuid(),
            OficinaId = oficina,
            ConversacionId = conversacion,
            EjecucionId = ejecucion,
            MensajeRespuestaId = respuesta,
            SolicitudId = solicitud,
            TareaId = tarea,
            VersionSolicitud = versionSolicitud,
            VersionTarea = versionTarea,
            Propuesta = propuesta,
            Decision = decision,
            Estado = "PENDIENTE",
            FechaCreacion = ahora
        };
    }

    public void ActualizarEvaluacion(string decision, long? versionSolicitud, long? versionTarea)
    {
        ReglasRegistro.Requerir(Estado == "PENDIENTE",
            "Una decision resuelta no puede reevaluarse.");
        ReglasRegistro.Texto(decision, nameof(decision));
        Decision = decision;
        VersionSolicitud = versionSolicitud;
        VersionTarea = versionTarea;
    }

    public void Confirmar(DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(Estado is "PENDIENTE" or "CONFIRMADA",
            "Una decision descartada no puede confirmarse.");
        if (Estado == "CONFIRMADA")
        {
            return;
        }

        Estado = "CONFIRMADA";
        FechaConfirmacion = ahora;
    }

    public void Descartar(string motivo, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(Estado == "PENDIENTE", "La decision ya fue resuelta.");
        ReglasRegistro.Texto(motivo, nameof(motivo));
        Estado = "DESCARTADA";
        Motivo = motivo;
        FechaConfirmacion = ahora;
    }
}
