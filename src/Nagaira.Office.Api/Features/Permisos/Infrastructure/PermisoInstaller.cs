using Nagaira.Office.Features.Permisos.Application.Interfaces;
using Nagaira.Office.Features.Permisos.Application.Services;
using Nagaira.Office.Features.Permisos.Application.Services.Interfaces;
using Nagaira.Office.Features.Permisos.Domain.Repositories;
using Nagaira.Office.Features.Permisos.Domain.Services;
using Nagaira.Office.Features.Permisos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Permisos.Infrastructure.Mappers;
using Nagaira.Office.Features.Permisos.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Permisos.Infrastructure;

public sealed class PermisoInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPermisoAppService, PermisoAppService>();
        services.AddScoped<IPermisoDomainService, PermisoDomainService>();
        services.AddScoped<IPermisoRepository, PermisoRepository>();
        services.AddSingleton<IPermisoMapper, PermisoMapper>();
    }
}
