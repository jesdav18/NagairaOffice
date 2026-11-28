using Nagaira.Office.Infrastructure.Health;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Infrastructure.Installers;

public sealed class HealthInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHealthChecks().AddCheck<OfficePersistenceHealthCheck>(nameof(OfficePersistenceHealthCheck));
    }
}
