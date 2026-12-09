using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.JerarquiasAgentes.Domain;

public sealed class JerarquiaAgentes : IJerarquiaAgentes
{
    public void Validar(Guid agente, Guid? supervisor, IReadOnlyCollection<Guid> agentesDisponibles,
        IReadOnlyCollection<SupervisionAgente> relaciones)
    {
        ReglasRegistro.Requerir(agentesDisponibles.Contains(agente),
            "El agente no esta disponible en esta oficina.");
        ReglasRegistro.Requerir(supervisor is null || agentesDisponibles.Contains(supervisor.Value),
            "El supervisor no esta disponible en esta oficina.");
        var superiores = relaciones.Where(x => x.VigenteHasta is null && x.AgenteId != agente)
            .ToDictionary(x => x.AgenteId, x => x.SupervisorId);
        var visitados = new HashSet<Guid> { agente };
        var actual = supervisor;
        while (actual.HasValue)
        {
            ReglasRegistro.Requerir(visitados.Add(actual.Value),
                "La relacion propuesta introduce un ciclo de supervision.");
            actual = superiores.GetValueOrDefault(actual.Value);
        }
    }
}
