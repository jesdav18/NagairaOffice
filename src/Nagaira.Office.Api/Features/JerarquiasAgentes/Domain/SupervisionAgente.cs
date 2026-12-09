using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.JerarquiasAgentes.Domain;

public sealed class SupervisionAgente
{
    private SupervisionAgente()
    {
    }

    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public Guid AgenteId { get; private set; }
    public Guid? SupervisorId { get; private set; }
    public long Version { get; private set; }
    public DateTimeOffset VigenteDesde { get; private set; }
    public DateTimeOffset? VigenteHasta { get; private set; }

    public static SupervisionAgente Crear(Guid oficina, Guid agente, Guid? supervisor,
        long versionAnterior, DateTimeOffset fecha)
    {
        ReglasRegistro.Identificador(oficina, nameof(OficinaId));
        ReglasRegistro.Identificador(agente, nameof(AgenteId));
        ReglasRegistro.Identificador(supervisor, nameof(SupervisorId));
        ReglasRegistro.Requerir(supervisor != agente, "Un agente no puede supervisarse a si mismo.");
        return new SupervisionAgente
        {
            Id = Guid.NewGuid(),
            OficinaId = oficina,
            AgenteId = agente,
            SupervisorId = supervisor,
            Version = checked(versionAnterior + 1),
            VigenteDesde = fecha.ToUniversalTime()
        };
    }

    public void Cerrar(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(VigenteHasta is null, "La relacion ya fue sustituida.");
        ReglasRegistro.Cronologia(VigenteDesde, fecha, nameof(VigenteHasta));
        VigenteHasta = fecha.ToUniversalTime();
    }
}
