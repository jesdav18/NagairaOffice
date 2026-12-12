using System.Collections.Immutable;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class ConfirmadorCheckpointAmbiental(IServiceScopeFactory scopes) : IConfirmadorCheckpointAmbiental
{
    private readonly object sincronizacion = new();
    private int limite;
    private int activos;
    private TaskCompletionSource cambio = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public void ConfigurarConcurrencia(int valor)
    {
        ReglasRegistro.Requerir(valor > 0, "La concurrencia de checkpoints debe estar configurada.");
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

    public async Task ConfirmarAsync(EscrituraCheckpointAmbiental escritura, bool conciliar, CancellationToken ct)
    {
        await AdquirirAsync(ct);
        try
        {
            await PersistirAsync(escritura, conciliar, ct);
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

    private async Task PersistirAsync(EscrituraCheckpointAmbiental escritura, bool conciliar, CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var repositorio = scope.ServiceProvider.GetRequiredService<ICheckpointAmbientalRepository>();
        try
        {
            var checkpoint = escritura.Checkpoint;
            if (conciliar)
            {
                var confirmada = await repositorio.ConsultarConfirmacionAsync(checkpoint.Identidad.OficinaId,
                    checkpoint.Identidad.Id, checkpoint.Marca.Version, checkpoint.Marca.Generacion,
                    escritura.Resoluciones.Select(r => r.ComandoId).ToImmutableArray(), ct);
                if (confirmada is not null)
                {
                    return;
                }
            }
            await repositorio.ConfirmarAtomicoAsync(escritura, ct);
        }
        catch (Exception error) when (!ct.IsCancellationRequested && FallosPersistencia.EsTransitorio(error))
        {
            throw new PersistenciaAmbientalPendienteException(FallosPersistencia.Describir(error));
        }
    }
}
