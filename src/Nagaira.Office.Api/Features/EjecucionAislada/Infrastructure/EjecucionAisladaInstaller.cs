using Nagaira.WebApi.Utilities.Configurations;
using Nagaira.Office.Features.EjecucionAislada.Application;
using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;

namespace Nagaira.Office.Features.EjecucionAislada.Infrastructure;

public sealed class EjecucionAisladaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<DockerWorkerOptions>(configuration.GetSection("DockerWorker"));
        services.AddScoped<PlanificadorDocker>();
        services.AddScoped<IProcesoDocker, ProcesoDocker>();
        services.AddScoped<ITransporteGit, TransporteGit>();
        services.AddScoped<IAlmacenEspacios, AlmacenEspacios>();
        services.AddScoped<IAdaptadorHerramienta, DockerAdaptador>();
    }
}
