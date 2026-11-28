using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.CatalogoGrafico.Application;

namespace Nagaira.Office.Features.Ambiente.Application;

public interface IAmbienteRepository
{
    Task<CuadroAmbiental> ActualizarAsync(Guid oficina, Guid? iniciarRevision, OrdenAmbiental? orden, bool detener, CancellationToken ct);
    Task<IReadOnlyList<EstadoAgente>> AgentesAsync(Guid oficina, CancellationToken ct);
}
public interface IAmbienteAppService
{
    Task<CuadroAmbiental> EstadoAsync(Guid oficina, CancellationToken ct);
    Task<CuadroAmbiental> IniciarAsync(Guid oficina, Guid revision, CancellationToken ct);
    Task<CuadroAmbiental> OrdenarAsync(Guid oficina, OrdenAmbiental orden, CancellationToken ct);
    Task<CuadroAmbiental> DetenerAsync(Guid oficina, CancellationToken ct);
    Task<IReadOnlyList<EstadoAgente>> AgentesAsync(Guid oficina, CancellationToken ct);
}
public sealed class AmbienteAppService(IAmbienteRepository repository, IAccesoCatalogo acceso) : IAmbienteAppService
{
    public async Task<CuadroAmbiental> EstadoAsync(Guid oficina, CancellationToken ct)
    { await acceso.ExigirAsync(oficina, false, ct); return await repository.ActualizarAsync(oficina, null, null, false, ct); }
    public async Task<CuadroAmbiental> IniciarAsync(Guid oficina, Guid revision, CancellationToken ct)
    { await acceso.ExigirAsync(oficina, true, ct); return await repository.ActualizarAsync(oficina, revision, null, false, ct); }
    public async Task<CuadroAmbiental> OrdenarAsync(Guid oficina, OrdenAmbiental orden, CancellationToken ct)
    { await acceso.ExigirAsync(oficina, true, ct); return await repository.ActualizarAsync(oficina, null, orden, false, ct); }
    public async Task<CuadroAmbiental> DetenerAsync(Guid oficina, CancellationToken ct)
    { await acceso.ExigirAsync(oficina, true, ct); return await repository.ActualizarAsync(oficina, null, null, true, ct); }
    public async Task<IReadOnlyList<EstadoAgente>> AgentesAsync(Guid oficina, CancellationToken ct)
    { await acceso.ExigirAsync(oficina, false, ct); return await repository.AgentesAsync(oficina, ct); }
}
