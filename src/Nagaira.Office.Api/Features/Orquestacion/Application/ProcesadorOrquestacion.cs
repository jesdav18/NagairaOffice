using Nagaira.Office.Features.AgentRuntime.Application;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Orquestacion.Application;

public interface IProcesadorOrquestacion
{
    Task<bool> ProcesarAsync(CancellationToken ct);
}

public interface IProcesoOrquestacionRepository : IRuntimeRepository
{
    Task PrepararProcesamientoAsync(CancellationToken ct);
    Task<IReadOnlyList<Guid>> CandidatasAsync(CancellationToken ct);
    Task<Ejecucion?> ReclamarAsync(Guid id, CancellationToken ct);
    bool EsInterrupcionRecuperable(Exception error);
    Task RegistrarInterrupcionAsync(Ejecucion ejecucion, Exception error, CancellationToken ct);
    Task RegistrarFalloAsync(Ejecucion ejecucion, Exception error, CancellationToken ct);
}

public sealed class ProcesadorOrquestacion(
    IProcesoOrquestacionRepository repository,
    RuntimeAgentes runtime) : IProcesadorOrquestacion
{
    public async Task<bool> ProcesarAsync(CancellationToken ct)
    {
        await repository.PrepararProcesamientoAsync(ct);
        var candidatas = await repository.CandidatasAsync(ct);
        foreach (var candidata in candidatas)
        {
            var ejecucion = await repository.ReclamarAsync(candidata, ct);
            if (ejecucion is null)
            {
                continue;
            }

            try
            {
                await runtime.EjecutarAsync(repository, ejecucion.Id,
                    ejecucion.TokenArrendamiento!.Value, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception error) when (repository.EsInterrupcionRecuperable(error))
            {
                await repository.RegistrarInterrupcionAsync(ejecucion, error, CancellationToken.None);
                throw;
            }
            catch (Exception error)
            {
                await repository.RegistrarFalloAsync(ejecucion, error, CancellationToken.None);
            }

            return true;
        }

        return false;
    }
}
