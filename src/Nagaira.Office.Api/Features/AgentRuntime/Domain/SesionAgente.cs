using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentRuntime.Domain;

public sealed class SesionAgente
{
    private SesionAgente()
    {
    }

    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public Guid ConversacionId { get; private set; }
    public Guid AgenteId { get; private set; }
    public Guid? TareaId { get; private set; }
    public Guid? ModeloId { get; private set; }
    public Guid? ProveedorId { get; private set; }
    public string Alcance { get; private set; } = string.Empty;
    public string HuellaConfiguracion { get; private set; } = string.Empty;
    public string Estado { get; private set; } = string.Empty;
    public string? MotivoCierre { get; private set; }
    public Guid? MensajeCheckpointId { get; private set; }
    public long SecuenciaCheckpoint { get; private set; }
    public long Version { get; private set; }
    public DateTimeOffset FechaCreacion { get; private set; }
    public DateTimeOffset? FechaCierre { get; private set; }

    public static SesionAgente Crear(Guid oficina, Guid conversacion, Guid agente,
        Guid? tarea, string alcance, string huella, DateTimeOffset fecha)
    {
        ReglasRegistro.Identificador(oficina, nameof(OficinaId));
        ReglasRegistro.Identificador(conversacion, nameof(ConversacionId));
        ReglasRegistro.Identificador(agente, nameof(AgenteId));
        ReglasRegistro.Texto(alcance, nameof(Alcance));
        ReglasRegistro.Texto(huella, nameof(HuellaConfiguracion));
        return new SesionAgente
        {
            Id = Guid.NewGuid(),
            OficinaId = oficina,
            ConversacionId = conversacion,
            AgenteId = agente,
            TareaId = tarea,
            Alcance = alcance,
            HuellaConfiguracion = huella,
            Estado = "ACTIVA",
            Version = 1,
            FechaCreacion = fecha.ToUniversalTime()
        };
    }

    public void ConfirmarCheckpoint(Guid mensaje, long secuencia, Guid? modelo, Guid? proveedor)
    {
        ReglasRegistro.Requerir(Estado == "ACTIVA", "La sesion ya fue cerrada.");
        ReglasRegistro.Identificador(mensaje, nameof(MensajeCheckpointId));
        ReglasRegistro.Requerir(secuencia > 0, "El checkpoint requiere una secuencia persistida.");
        if (secuencia <= SecuenciaCheckpoint)
        {
            ReglasRegistro.Requerir(secuencia != SecuenciaCheckpoint || MensajeCheckpointId == mensaje,
                "La secuencia pertenece a otro checkpoint.");
            return;
        }

        MensajeCheckpointId = mensaje;
        SecuenciaCheckpoint = secuencia;
        ModeloId = modelo ?? ModeloId;
        ProveedorId = proveedor ?? ProveedorId;
        Version++;
    }

    public void Cerrar(string motivo, DateTimeOffset fecha)
    {
        ReglasRegistro.Texto(motivo, nameof(MotivoCierre));
        if (Estado != "ACTIVA")
        {
            return;
        }

        ReglasRegistro.Cronologia(FechaCreacion, fecha, nameof(FechaCierre));
        Estado = "CERRADA";
        MotivoCierre = motivo;
        FechaCierre = fecha.ToUniversalTime();
        Version++;
    }
}
