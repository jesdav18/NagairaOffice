using Nagaira.Office.Features.OficinasApariencias.Application.Interfaces;
using Nagaira.Office.Features.OficinasApariencias.Application.Services;
using Nagaira.Office.Features.OficinasApariencias.Application.Services.Interfaces;
using Nagaira.Office.Features.OficinasApariencias.Domain.Repositories;
using Nagaira.Office.Features.OficinasApariencias.Domain.Services;
using Nagaira.Office.Features.OficinasApariencias.Domain.Services.Interfaces;
using Nagaira.Office.Features.OficinasApariencias.Infrastructure.Mappers;
using Nagaira.Office.Features.OficinasApariencias.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.OficinasApariencias.Infrastructure;

public sealed class OficinaAparienciaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IOficinaAparienciaAppService, OficinaAparienciaAppService>();
        services.AddScoped<IOficinaAparienciaDomainService, OficinaAparienciaDomainService>();
        services.AddScoped<IOficinaAparienciaRepository, OficinaAparienciaRepository>();
        services.AddSingleton<IOficinaAparienciaMapper, OficinaAparienciaMapper>();
    }
}
