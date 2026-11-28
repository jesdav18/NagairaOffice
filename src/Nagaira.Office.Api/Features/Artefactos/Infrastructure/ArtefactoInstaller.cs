using Nagaira.Office.Features.Artefactos.Application.Interfaces;
using Nagaira.Office.Features.Artefactos.Application.Services;
using Nagaira.Office.Features.Artefactos.Application.Services.Interfaces;
using Nagaira.Office.Features.Artefactos.Domain.Repositories;
using Nagaira.Office.Features.Artefactos.Domain.Services;
using Nagaira.Office.Features.Artefactos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Artefactos.Infrastructure.Mappers;
using Nagaira.Office.Features.Artefactos.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Artefactos.Infrastructure;

public sealed class ArtefactoInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IArtefactoAppService, ArtefactoAppService>();
        services.AddScoped<IArtefactoDomainService, ArtefactoDomainService>();
        services.AddScoped<IArtefactoRepository, ArtefactoRepository>();
        services.AddSingleton<IArtefactoMapper, ArtefactoMapper>();
    }
}
