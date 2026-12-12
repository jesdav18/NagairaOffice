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
        services.Configure<RuntimeAmbientalOptions>(configuration.GetSection("RuntimeAmbiental"));
        services.AddSingleton<CacheEntornosAmbientales>();
        services.AddSingleton<ILectorActualizacionAmbiental, LectorActualizacionAmbiental>();
        services.AddScoped<IEntornoAmbientalRepository, EntornoAmbientalRepository>();
        services.AddScoped<IInvalidacionAmbientalRepository, InvalidacionAmbientalRepository>();
        services.AddScoped<ICheckpointAmbientalRepository, CheckpointAmbientalRepository>();
        services.AddScoped<IComandosAmbientalesRepository, ComandosAmbientalesRepository>();
        services.AddScoped<IRuntimeAmbientalAppService, RuntimeAmbientalAppService>();
        services.AddScoped<ProcesadorOficinaAmbiental>();
        services.AddSingleton<IConfirmadorCheckpointAmbiental, ConfirmadorCheckpointAmbiental>();
        services.AddSingleton<PropiedadAnfitrionAmbiental>();
        services.AddSingleton<AnfitrionAmbiental>();
        services.AddSingleton<IAnfitrionAmbiental>(provider => provider.GetRequiredService<AnfitrionAmbiental>());
        services.AddHostedService(provider => provider.GetRequiredService<AnfitrionAmbiental>());
        services.AddSingleton<MotorAmbiental>();
        services.AddScoped<IAmbienteRepository, AmbienteRepository>();
        services.AddScoped<IAmbienteAppService, AmbienteAppService>();
    }
}
