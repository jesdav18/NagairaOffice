using Nagaira.Office.Features.Presupuestos.Application;
using Nagaira.Office.Features.Presupuestos.Domain;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Presupuestos.Infrastructure;

public sealed class PresupuestosInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IExposicionPresupuesto, ExposicionPresupuesto>();
        services.AddScoped<IReglasPresupuesto, ReglasPresupuesto>();
        services.AddScoped<PresupuestosRepository>();
        services.AddScoped<IPresupuestosRepository>(provider =>
            provider.GetRequiredService<PresupuestosRepository>());
        services.AddScoped<IAdmisionPresupuesto>(provider =>
            provider.GetRequiredService<PresupuestosRepository>());
        services.AddScoped<IPresupuestosAppService, PresupuestosAppService>();
    }
}
