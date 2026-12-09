namespace Nagaira.Office.Features.JerarquiasAgentes.Domain;

public interface IJerarquiaAgentes
{
    void Validar(Guid agente, Guid? supervisor, IReadOnlyCollection<Guid> agentesDisponibles,
        IReadOnlyCollection<SupervisionAgente> relaciones);
}

public interface IJerarquiaAgentesRepository
{
    Task<IReadOnlyList<SupervisionAgente>> ListarAsync(Guid oficina, CancellationToken ct);
    Task<IReadOnlyCollection<Guid>> AgentesDisponiblesAsync(Guid oficina, CancellationToken ct);
    Task AgregarAsync(SupervisionAgente relacion, CancellationToken ct);
    Task GuardarAsync(CancellationToken ct);
}
