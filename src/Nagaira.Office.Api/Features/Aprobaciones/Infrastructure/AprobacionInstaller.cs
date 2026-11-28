using Nagaira.Office.Features.Aprobaciones.Application.Interfaces;
using Nagaira.Office.Features.Aprobaciones.Application.Services;
using Nagaira.Office.Features.Aprobaciones.Application.Services.Interfaces;
using Nagaira.Office.Features.Aprobaciones.Domain.Repositories;
using Nagaira.Office.Features.Aprobaciones.Domain.Services;
using Nagaira.Office.Features.Aprobaciones.Domain.Services.Interfaces;
using Nagaira.Office.Features.Aprobaciones.Infrastructure.Mappers;
using Nagaira.Office.Features.Aprobaciones.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Aprobaciones.Infrastructure;

public sealed class AprobacionInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAprobacionAppService, AprobacionAppService>();
        services.AddScoped<IAprobacionDomainService, AprobacionDomainService>();
        services.AddScoped<IAprobacionRepository, AprobacionRepository>();
        services.AddSingleton<IAprobacionMapper, AprobacionMapper>();
    }
}
