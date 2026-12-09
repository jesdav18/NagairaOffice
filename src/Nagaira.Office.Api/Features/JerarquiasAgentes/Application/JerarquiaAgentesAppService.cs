using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.JerarquiasAgentes.Domain;
using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.JerarquiasAgentes.Application;

public sealed record CambiarSupervisor(Guid? SupervisorId, long Version);

public interface IJerarquiaAgentesAppService
{
    Task<IReadOnlyList<SupervisionAgente>> ListarAsync(Guid oficina, CancellationToken ct);
    Task<SupervisionAgente> CambiarAsync(Guid oficina, Guid agente, CambiarSupervisor cambio,
        CancellationToken ct);
}

public sealed class JerarquiaAgentesAppService(IJerarquiaAgentesRepository repository,
    IJerarquiaAgentes dominio, IAccesoCatalogo acceso, IEscrituraTransaccional escritura,
    TimeProvider reloj) : IJerarquiaAgentesAppService
{
    public async Task<IReadOnlyList<SupervisionAgente>> ListarAsync(Guid oficina, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        return await repository.ListarAsync(oficina, ct);
    }

    public async Task<SupervisionAgente> CambiarAsync(Guid oficina, Guid agente,
        CambiarSupervisor cambio, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        return await escritura.EjecutarAsync(async () =>
        {
            var relaciones = await repository.ListarAsync(oficina, ct);
            var vigente = relaciones.SingleOrDefault(x => x.AgenteId == agente && x.VigenteHasta is null);
            ReglasRegistro.Requerir((vigente?.Version ?? 0) == cambio.Version,
                "La jerarquia cambio. Actualiza la configuracion antes de guardar.");
            var disponibles = await repository.AgentesDisponiblesAsync(oficina, ct);
            dominio.Validar(agente, cambio.SupervisorId, disponibles, relaciones);
            if (vigente is not null && vigente.SupervisorId == cambio.SupervisorId)
            {
                return vigente;
            }

            var ahora = reloj.GetUtcNow();
            vigente?.Cerrar(ahora);
            await repository.GuardarAsync(ct);
            var relacion = SupervisionAgente.Crear(oficina, agente, cambio.SupervisorId,
                cambio.Version, ahora);
            await repository.AgregarAsync(relacion, ct);
            await repository.GuardarAsync(ct);
            return relacion;
        }, ct);
    }
}
