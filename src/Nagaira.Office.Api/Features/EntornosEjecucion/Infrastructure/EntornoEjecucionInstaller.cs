using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.EntornosEjecucion.Infrastructure;

public sealed class EntornoEjecucionInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IConfiguracionRepository<EntornoEjecucion>, ConfiguracionRepository<EntornoEjecucion>>();
        services.AddScoped<IReglasConfiguracion<EntornoEjecucion>, EntornoEjecucionReglas>();
        services.AddScoped<ConfiguracionAppService<EntornoEjecucion, EntornoEjecucionDatos>>();
    }
}
