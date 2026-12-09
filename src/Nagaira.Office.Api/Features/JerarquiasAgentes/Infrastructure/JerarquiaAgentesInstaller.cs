using Nagaira.Office.Features.JerarquiasAgentes.Application;
using Nagaira.Office.Features.JerarquiasAgentes.Domain;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.JerarquiasAgentes.Infrastructure;

public sealed class JerarquiaAgentesInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IJerarquiaAgentes, JerarquiaAgentes>();
        services.AddScoped<IJerarquiaAgentesRepository, JerarquiaAgentesRepository>();
        services.AddScoped<IJerarquiaAgentesAppService, JerarquiaAgentesAppService>();
    }
}
