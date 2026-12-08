using Nagaira.WebApi.Utilities.Configurations;
using Nagaira.Office.Features.Orquestacion.Application;
namespace Nagaira.Office.Features.Orquestacion.Infrastructure;
public sealed class OrquestacionInstaller:IInstaller
{
    public void InstallServices(IServiceCollection services,IConfiguration configuration)
    {
        services.AddScoped<OrquestacionAppService>();services.AddScoped<IOrquestacionRepository,OrquestacionRepository>();services.AddScoped<PresupuestoOrquestacion>();services.AddHostedService<OrquestacionWorker>();
    }
}
public sealed class OrquestacionWorker(IServiceScopeFactory scopes,IConfiguration configuration,ILogger<OrquestacionWorker> logger):BackgroundService
{
    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if(!configuration.GetValue<bool>("Orquestacion:Habilitada"))return Task.CompletedTask;
        return Task.WhenAll(Enumerable.Range(0,Math.Clamp(configuration.GetValue("Orquestacion:Trabajadores",4),1,32)).Select(_=>Loop(stoppingToken)));
    }
    private async Task Loop(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested){
            var delay=TimeSpan.FromSeconds(1);
            try{await using var scope=scopes.CreateAsyncScope();await scope.ServiceProvider.GetRequiredService<IOrquestacionRepository>().Procesar(ct);}
            catch(OperationCanceledException) when(ct.IsCancellationRequested){break;}
            catch(Exception ex){logger.LogWarning("Orquestacion detenida temporalmente ({Tipo}); compruebe migracion manual y configuracion.",ex.GetType().Name);delay=TimeSpan.FromSeconds(30);}
            try{await Task.Delay(delay,ct);}catch(OperationCanceledException){break;}
        }
    }
}
