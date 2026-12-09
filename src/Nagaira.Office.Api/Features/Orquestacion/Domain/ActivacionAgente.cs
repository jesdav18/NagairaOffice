using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public sealed class ActivacionAgente
{
    private ActivacionAgente()
    {
    }

    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public Guid ConversacionId { get; private set; }
    public Guid AgenteId { get; private set; }
    public Guid? SolicitudId { get; private set; }
    public Guid? TareaId { get; private set; }
    public Guid EjecucionId { get; private set; }
    public string ClaveOperacion { get; private set; } = string.Empty;
    public string Tipo { get; private set; } = string.Empty;
    public DateTimeOffset FechaCreacion { get; private set; }

    public static ActivacionAgente Crear(Guid oficina, Guid conversacion, Guid agente,
        Guid? solicitud, Guid? tarea, Guid ejecucion, string clave, string tipo, DateTimeOffset ahora)
    {
        ReglasRegistro.Identificador(oficina, nameof(oficina));
        ReglasRegistro.Identificador(conversacion, nameof(conversacion));
        ReglasRegistro.Identificador(agente, nameof(agente));
        ReglasRegistro.Identificador(ejecucion, nameof(ejecucion));
        ReglasRegistro.Texto(clave, nameof(clave));
        ReglasRegistro.Texto(tipo, nameof(tipo));
        return new ActivacionAgente
        {
            Id = Guid.NewGuid(),
            OficinaId = oficina,
            ConversacionId = conversacion,
            AgenteId = agente,
            SolicitudId = solicitud,
            TareaId = tarea,
            EjecucionId = ejecucion,
            ClaveOperacion = clave,
            Tipo = tipo,
            FechaCreacion = ahora
        };
    }

    public void ValidarDestino(Guid agente, Guid? tarea, string tipo)
    {
        ReglasRegistro.Requerir(AgenteId == agente && TareaId == tarea && Tipo == tipo,
            "La activacion ya existe con otro destinatario o trabajo.");
    }
}
