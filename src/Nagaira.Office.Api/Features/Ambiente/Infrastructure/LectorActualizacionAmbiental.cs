using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class LectorActualizacionAmbiental(IServiceScopeFactory scopes) : ILectorActualizacionAmbiental
{
    private readonly object sincronizacion = new();
    private int limite;
    private int activos;
    private TaskCompletionSource cambio = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void ConfigurarConcurrencia(int valor)
    {
        ReglasRegistro.Requerir(valor > 0, "La concurrencia de lecturas ambientales debe estar configurada.");
        lock (sincronizacion)
        {
            limite = valor;
            NotificarCambio();
        }
    }

    private void NotificarCambio()
    {
        var anterior = cambio;
        cambio = new(TaskCreationOptions.RunContinuationsAsynchronously);
        anterior.TrySetResult();
    }

    private async Task AdquirirAsync(CancellationToken ct)
    {
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            Task esperar;
            lock (sincronizacion)
            {
                if (activos < limite)
                {
                    activos++;
                    return;
                }
                esperar = cambio.Task;
            }
            await esperar.WaitAsync(ct);
        }
    }

    public async Task<ActualizacionAmbiental> LeerAsync(Guid oficina, CancellationToken ct)
    {
        await AdquirirAsync(ct);
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var entorno = await scope.ServiceProvider.GetRequiredService<IEntornoAmbientalRepository>().LeerAsync(oficina, ct);
            var comandos = await scope.ServiceProvider.GetRequiredService<IComandosAmbientalesRepository>().PendientesOrdenadosAsync(oficina, ct);
            return new(entorno, comandos);
        }
        catch (Exception error) when (!ct.IsCancellationRequested && FallosPersistencia.EsTransitorio(error))
        {
            throw new PersistenciaAmbientalPendienteException(FallosPersistencia.Describir(error));
        }
        finally
        {
            lock (sincronizacion)
            {
                activos--;
                NotificarCambio();
            }
        }
    }
}
