using Nagaira.Office.Features.Capacidades.Application.Interfaces;
using Nagaira.Office.Features.Capacidades.Application.Services;
using Nagaira.Office.Features.Capacidades.Application.Services.Interfaces;
using Nagaira.Office.Features.Capacidades.Domain.Repositories;
using Nagaira.Office.Features.Capacidades.Domain.Services;
using Nagaira.Office.Features.Capacidades.Domain.Services.Interfaces;
using Nagaira.Office.Features.Capacidades.Infrastructure.Mappers;
using Nagaira.Office.Features.Capacidades.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Capacidades.Infrastructure;

public sealed class CapacidadInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ICapacidadAppService, CapacidadAppService>();
        services.AddScoped<ICapacidadDomainService, CapacidadDomainService>();
        services.AddScoped<ICapacidadRepository, CapacidadRepository>();
        services.AddSingleton<ICapacidadMapper, CapacidadMapper>();
    }
}
