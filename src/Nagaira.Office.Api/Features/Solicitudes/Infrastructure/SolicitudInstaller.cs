using Nagaira.Office.Features.Solicitudes.Application.Interfaces;
using Nagaira.Office.Features.Solicitudes.Application.Services;
using Nagaira.Office.Features.Solicitudes.Application.Services.Interfaces;
using Nagaira.Office.Features.Solicitudes.Domain.Repositories;
using Nagaira.Office.Features.Solicitudes.Domain.Services;
using Nagaira.Office.Features.Solicitudes.Domain.Services.Interfaces;
using Nagaira.Office.Features.Solicitudes.Infrastructure.Mappers;
using Nagaira.Office.Features.Solicitudes.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Solicitudes.Infrastructure;

public sealed class SolicitudInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ISolicitudAppService, SolicitudAppService>();
        services.AddScoped<ISolicitudDomainService, SolicitudDomainService>();
        services.AddScoped<ISolicitudRepository, SolicitudRepository>();
        services.AddSingleton<ISolicitudMapper, SolicitudMapper>();
    }
}
