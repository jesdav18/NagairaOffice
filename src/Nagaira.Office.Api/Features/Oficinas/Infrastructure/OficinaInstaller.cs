using Nagaira.Office.Features.Oficinas.Application.Interfaces;
using Nagaira.Office.Features.Oficinas.Application.Services;
using Nagaira.Office.Features.Oficinas.Application.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Repositories;
using Nagaira.Office.Features.Oficinas.Domain.Services;
using Nagaira.Office.Features.Oficinas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Infrastructure.Mappers;
using Nagaira.Office.Features.Oficinas.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Oficinas.Infrastructure;

public sealed class OficinaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IOficinaAppService, OficinaAppService>();
        services.AddScoped<IOficinaDomainService, OficinaDomainService>();
        services.AddScoped<IOficinaRepository, OficinaRepository>();
        services.AddSingleton<IOficinaMapper, OficinaMapper>();
    }
}
