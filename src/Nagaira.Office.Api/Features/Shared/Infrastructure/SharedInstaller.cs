using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Shared.Infrastructure;

public sealed class SharedInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IIntegridadRepository, IntegridadRepository>();
        services.AddScoped<IntegridadReferencias>();
        services.AddScoped<IntegridadGrafoTareas>();
        services.AddScoped<IntegridadCoherencia>();
        services.AddScoped<IEscrituraTransaccional, EscrituraTransaccional>();
    }
}
