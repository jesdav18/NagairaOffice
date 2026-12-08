using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.AccionesHerramientas.Infrastructure;

public sealed class AccionHerramientaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IConfiguracionRepository<AccionHerramienta>, ConfiguracionRepository<AccionHerramienta>>();
        services.AddScoped<IReglasConfiguracion<AccionHerramienta>, AccionHerramientaReglas>();
        services.AddScoped<ConfiguracionAppService<AccionHerramienta, AccionHerramientaDatos>>();
    }
}
