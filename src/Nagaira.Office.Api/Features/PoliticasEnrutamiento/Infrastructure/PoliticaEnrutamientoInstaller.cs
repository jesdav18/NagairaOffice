using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Interfaces;
using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Services;
using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Services.Interfaces;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Repositories;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Services;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Services.Interfaces;
using Nagaira.Office.Features.PoliticasEnrutamiento.Infrastructure.Mappers;
using Nagaira.Office.Features.PoliticasEnrutamiento.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Infrastructure;

public sealed class PoliticaEnrutamientoInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IPoliticaEnrutamientoAppService, PoliticaEnrutamientoAppService>();
        services.AddScoped<IPoliticaEnrutamientoDomainService, PoliticaEnrutamientoDomainService>();
        services.AddScoped<IPoliticaEnrutamientoRepository, PoliticaEnrutamientoRepository>();
        services.AddSingleton<IPoliticaEnrutamientoMapper, PoliticaEnrutamientoMapper>();
    }
}
