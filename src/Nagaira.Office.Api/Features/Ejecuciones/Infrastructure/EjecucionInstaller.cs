using Nagaira.Office.Features.Ejecuciones.Application.Interfaces;
using Nagaira.Office.Features.Ejecuciones.Application.Services;
using Nagaira.Office.Features.Ejecuciones.Application.Services.Interfaces;
using Nagaira.Office.Features.Ejecuciones.Domain.Repositories;
using Nagaira.Office.Features.Ejecuciones.Domain.Services;
using Nagaira.Office.Features.Ejecuciones.Domain.Services.Interfaces;
using Nagaira.Office.Features.Ejecuciones.Infrastructure.Mappers;
using Nagaira.Office.Features.Ejecuciones.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Ejecuciones.Infrastructure;

public sealed class EjecucionInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IEjecucionAppService, EjecucionAppService>();
        services.AddScoped<IEjecucionDomainService, EjecucionDomainService>();
        services.AddScoped<IEjecucionRepository, EjecucionRepository>();
        services.AddSingleton<IEjecucionMapper, EjecucionMapper>();
    }
}
