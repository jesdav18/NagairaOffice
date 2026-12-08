using Nagaira.WebApi.Utilities.Configurations;
using Nagaira.Office.Features.AgentRuntime.Application;

namespace Nagaira.Office.Features.AgentRuntime.Infrastructure;

public sealed class AgentRuntimeInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<RuntimeAgentes>();
    }
}
