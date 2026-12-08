using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.ConexionesHerramientas.Infrastructure;

public sealed class ConexionHerramientaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IConfiguracionRepository<ConexionHerramienta>, ConfiguracionRepository<ConexionHerramienta>>();
        services.AddScoped<IReglasConfiguracion<ConexionHerramienta>, ConexionHerramientaReglas>();
        services.AddScoped<ConfiguracionAppService<ConexionHerramienta, ConexionHerramientaDatos>>();
    }
}
