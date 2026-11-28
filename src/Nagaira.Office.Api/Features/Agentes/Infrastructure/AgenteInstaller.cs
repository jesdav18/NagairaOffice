using Nagaira.Office.Features.Agentes.Application.Interfaces;
using Nagaira.Office.Features.Agentes.Application.Services;
using Nagaira.Office.Features.Agentes.Application.Services.Interfaces;
using Nagaira.Office.Features.Agentes.Domain.Repositories;
using Nagaira.Office.Features.Agentes.Domain.Services;
using Nagaira.Office.Features.Agentes.Domain.Services.Interfaces;
using Nagaira.Office.Features.Agentes.Infrastructure.Mappers;
using Nagaira.Office.Features.Agentes.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Agentes.Infrastructure;

public sealed class AgenteInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAgenteAppService, AgenteAppService>();
        services.AddScoped<IAgenteDomainService, AgenteDomainService>();
        services.AddScoped<IAgenteRepository, AgenteRepository>();
        services.AddSingleton<IAgenteMapper, AgenteMapper>();
    }
}
