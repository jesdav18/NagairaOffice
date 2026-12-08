using Nagaira.Office.Features.CapacidadesConfiguracion.Application;
using Nagaira.Office.Features.CapacidadesConfiguracion.Domain;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.CapacidadesConfiguracion.Infrastructure;

public sealed class CapacidadesConfiguracionInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ICapacidadesConfiguracionRepository, CapacidadesConfiguracionRepository>();
        services.AddScoped<ReglasCapacidades>();
        services.AddScoped<CapacidadesConfiguracionAppService>();
        services.AddScoped<AccesoRepositorioAppService>();
    }
}
