using Nagaira.Office.Features.AgentesModelos.Application.Interfaces;
using Nagaira.Office.Features.AgentesModelos.Application.Services;
using Nagaira.Office.Features.AgentesModelos.Application.Services.Interfaces;
using Nagaira.Office.Features.AgentesModelos.Domain.Repositories;
using Nagaira.Office.Features.AgentesModelos.Domain.Services;
using Nagaira.Office.Features.AgentesModelos.Domain.Services.Interfaces;
using Nagaira.Office.Features.AgentesModelos.Infrastructure.Mappers;
using Nagaira.Office.Features.AgentesModelos.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.AgentesModelos.Infrastructure;

public sealed class AgenteModeloInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IAgenteModeloAppService, AgenteModeloAppService>();
        services.AddScoped<IAgenteModeloDomainService, AgenteModeloDomainService>();
        services.AddScoped<IAgenteModeloRepository, AgenteModeloRepository>();
        services.AddSingleton<IAgenteModeloMapper, AgenteModeloMapper>();
    }
}
