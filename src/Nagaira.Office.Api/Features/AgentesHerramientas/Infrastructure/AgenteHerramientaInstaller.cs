using Nagaira.Office.Features.AgentesHerramientas.Application.Interfaces;
using Nagaira.Office.Features.AgentesHerramientas.Application.Services;
using Nagaira.Office.Features.AgentesHerramientas.Application.Services.Interfaces;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Repositories;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Services;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Services.Interfaces;
using Nagaira.Office.Features.AgentesHerramientas.Infrastructure.Mappers;
using Nagaira.Office.Features.AgentesHerramientas.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.AgentesHerramientas.Infrastructure;

public sealed class AgenteHerramientaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAgenteHerramientaAppService, AgenteHerramientaAppService>();
        services.AddScoped<IAgenteHerramientaDomainService, AgenteHerramientaDomainService>();
        services.AddScoped<IAgenteHerramientaRepository, AgenteHerramientaRepository>();
        services.AddSingleton<IAgenteHerramientaMapper, AgenteHerramientaMapper>();
    }
}
