using Nagaira.WebApi.Utilities.Configurations;
using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Orquestacion.Domain.Services.Interfaces;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed class OrquestacionInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddSingleton<Nagaira.Office.Features.Orquestacion.Domain.IContextoOperativo, Nagaira.Office.Features.Orquestacion.Domain.ContextoOperativo>();
        services.AddScoped<IPlanificadorDelegacion, PlanificadorDelegacion>();
        services.AddScoped<ICicloOrquestacion, CicloOrquestacion>();
        services.AddSingleton<IContinuidadComunicacion, ContinuidadComunicacion>();
        services.AddSingleton<IContextoEntregables, ContextoEntregables>();
        services.AddScoped<IRecuperacionOperativa, RecuperacionOperativa>();
        services.AddSingleton<ILecturaContexto, LecturaContexto>();
        services.AddSingleton<ISeguimientoConversacion, SeguimientoConversacion>();
        services.AddScoped<OrquestacionAppService>();
        services.AddScoped<IOrquestacionAppService>(provider =>
            provider.GetRequiredService<OrquestacionAppService>());
        services.AddScoped<OrquestacionRepository>();
        services.AddScoped<IOrquestacionRepository>(provider =>
            provider.GetRequiredService<OrquestacionRepository>());
        services.AddScoped<IProcesoOrquestacionRepository>(provider =>
            provider.GetRequiredService<OrquestacionRepository>());
        services.AddScoped<IProcesadorOrquestacion, ProcesadorOrquestacion>();
        services.AddScoped<PresupuestoOrquestacion>();
        services.AddHostedService<OrquestacionWorker>();
    }
}
