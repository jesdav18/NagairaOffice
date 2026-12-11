using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class AmbienteInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IConfiguracionRuntimeAmbientalRepository, ConfiguracionRuntimeAmbientalRepository>();
        services.AddScoped<IConfiguracionRuntimeAmbientalService, ConfiguracionRuntimeAmbientalService>();
        services.AddSingleton<MotorAmbiental>();
        services.AddScoped<IAmbienteRepository, AmbienteRepository>();
        services.AddScoped<IAmbienteAppService, AmbienteAppService>();
    }
}
