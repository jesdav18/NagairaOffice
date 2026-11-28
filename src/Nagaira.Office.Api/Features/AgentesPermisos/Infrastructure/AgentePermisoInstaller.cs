using Nagaira.Office.Features.AgentesPermisos.Application.Interfaces;
using Nagaira.Office.Features.AgentesPermisos.Application.Services;
using Nagaira.Office.Features.AgentesPermisos.Application.Services.Interfaces;
using Nagaira.Office.Features.AgentesPermisos.Domain.Repositories;
using Nagaira.Office.Features.AgentesPermisos.Domain.Services;
using Nagaira.Office.Features.AgentesPermisos.Domain.Services.Interfaces;
using Nagaira.Office.Features.AgentesPermisos.Infrastructure.Mappers;
using Nagaira.Office.Features.AgentesPermisos.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.AgentesPermisos.Infrastructure;

public sealed class AgentePermisoInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAgentePermisoAppService, AgentePermisoAppService>();
        services.AddScoped<IAgentePermisoDomainService, AgentePermisoDomainService>();
        services.AddScoped<IAgentePermisoRepository, AgentePermisoRepository>();
        services.AddSingleton<IAgentePermisoMapper, AgentePermisoMapper>();
    }
}
