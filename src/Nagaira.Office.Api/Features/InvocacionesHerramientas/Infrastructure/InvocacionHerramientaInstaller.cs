using Nagaira.WebApi.Utilities.Configurations;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;

public sealed class InvocacionHerramientaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IInvocacionHerramientaRepository, InvocacionHerramientaRepository>();
        services.AddScoped<IAdaptadorHerramienta, LecturaArtefactosAdaptador>();
        services.AddScoped<MotorHerramientas>();
        services.AddScoped<InvocacionHerramientaAppService>();
    }
}
