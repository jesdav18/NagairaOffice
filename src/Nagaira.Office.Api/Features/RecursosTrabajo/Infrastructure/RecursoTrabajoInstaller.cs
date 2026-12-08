using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.RecursosTrabajo.Infrastructure;

public sealed class RecursoTrabajoInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IConfiguracionRepository<RecursoTrabajo>, ConfiguracionRepository<RecursoTrabajo>>();
        services.AddScoped<IReglasConfiguracion<RecursoTrabajo>, RecursoTrabajoReglas>();
        services.AddScoped<ConfiguracionAppService<RecursoTrabajo, RecursoTrabajoDatos>>();
    }
}
