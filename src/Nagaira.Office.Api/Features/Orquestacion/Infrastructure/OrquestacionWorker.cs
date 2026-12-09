using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed class OrquestacionWorker(
    IServiceScopeFactory scopes,
    IConfiguration configuration,
    ILogger<OrquestacionWorker> logger) : BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue<bool>("Orquestacion:Habilitada"))
        {
            return Task.CompletedTask;
        }

        var trabajadores = Math.Clamp(configuration.GetValue("Orquestacion:Trabajadores", 4), 1, 32);
        return Task.WhenAll(Enumerable.Range(0, trabajadores).Select(_ => Procesar(stoppingToken)));
    }

    private async Task Procesar(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            var demora = TimeSpan.FromSeconds(1);
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<RecuperacionPersistencia>().ProcesarAsync(ct);
                await scope.ServiceProvider.GetRequiredService<IProcesadorOrquestacion>().ProcesarAsync(ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogWarning("Turno interrumpido; el worker volvera a consultar. Causa: {Causa}",
                    FallosPersistencia.Describir(error));
                demora = TimeSpan.FromSeconds(30);
            }

            try
            {
                await Task.Delay(demora, ct);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                break;
            }
        }
    }
}
