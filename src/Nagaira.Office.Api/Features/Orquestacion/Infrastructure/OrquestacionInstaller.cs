using Nagaira.WebApi.Utilities.Configurations;
using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Orquestacion.Domain.Services.Interfaces;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed class OrquestacionInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPlanificadorDelegacion, PlanificadorDelegacion>();
        services.AddScoped<ICicloOrquestacion, CicloOrquestacion>();
        services.AddScoped<OrquestacionAppService>();
        services.AddScoped<IOrquestacionAppService>(provider =>
            provider.GetRequiredService<OrquestacionAppService>());
        services.AddScoped<OrquestacionRepository>();
        services.AddScoped<IOrquestacionRepository>(provider =>
            provider.GetRequiredService<OrquestacionRepository>());
        services.AddScoped<PresupuestoOrquestacion>();
        services.AddHostedService<OrquestacionWorker>();
    }
}
