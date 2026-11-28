using Nagaira.Office.Features.Memorias.Application.Interfaces;
using Nagaira.Office.Features.Memorias.Application.Services;
using Nagaira.Office.Features.Memorias.Application.Services.Interfaces;
using Nagaira.Office.Features.Memorias.Domain.Repositories;
using Nagaira.Office.Features.Memorias.Domain.Services;
using Nagaira.Office.Features.Memorias.Domain.Services.Interfaces;
using Nagaira.Office.Features.Memorias.Infrastructure.Mappers;
using Nagaira.Office.Features.Memorias.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Memorias.Infrastructure;

public sealed class MemoriaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IMemoriaAppService, MemoriaAppService>();
        services.AddScoped<IMemoriaDomainService, MemoriaDomainService>();
        services.AddScoped<IMemoriaRepository, MemoriaRepository>();
        services.AddSingleton<IMemoriaMapper, MemoriaMapper>();
    }
}
