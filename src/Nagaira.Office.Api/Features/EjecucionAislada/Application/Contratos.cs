using Nagaira.Office.Features.EjecucionAislada.Domain;

namespace Nagaira.Office.Features.EjecucionAislada.Application;

public interface IProcesoDocker
{
    Task<ResultadoDocker> EjecutarAsync(PlanDocker plan, string operacionId,
        IReadOnlyDictionary<Guid, string> snapshots, CancellationToken ct);
}

public interface IAlmacenEspacios
{
    Task<IAsyncDisposable> BloquearAsync(PlanDocker plan, CancellationToken ct);
    Task<Dictionary<Guid, string>> LeerAsync(PlanDocker plan, CancellationToken ct);
    Task GuardarAsync(PlanDocker plan, IReadOnlyDictionary<Guid, string> snapshots, CancellationToken ct);
}
