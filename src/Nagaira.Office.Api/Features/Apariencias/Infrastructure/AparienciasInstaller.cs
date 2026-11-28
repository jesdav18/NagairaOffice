using Nagaira.Office.Features.Apariencias.Application;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Apariencias.Infrastructure;

public sealed class AparienciasInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAparienciasRepository, AparienciasRepository>();
        services.AddScoped<IRecursosApariencia, RecursosApariencia>();
        services.AddScoped<IAparienciasAppService, AparienciasAppService>();
    }
}
