using Nagaira.WebApi.Utilities.Configurations;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure;

public sealed class IntegracionesHerramientasInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ICredencialExterna, CredencialExterna>();
        services.AddScoped<ITransporteExterno, TransporteExterno>();
        services.AddScoped<ITransporteBinario, TransporteExterno>();
        services.AddScoped<IDescubrimientoRepository, DescubrimientoRepository>();
        services.AddScoped<ClienteMcp>();
        services.AddScoped<DescubrimientoAppService>();
        services.AddScoped<IAdaptadorHerramienta, RestAdaptador>();
        services.AddScoped<IAdaptadorHerramienta, McpAdaptador>();
    }
}
