using Microsoft.Extensions.Diagnostics.HealthChecks;
using Nagaira.Office.Features.Oficinas.Domain.Repositories;

namespace Nagaira.Office.Infrastructure.Health;

public sealed class OfficePersistenceHealthCheck(IServiceScopeFactory scopeFactory) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext context,
        CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<IOficinaRepository>();
        await repository.ComprobarPersistenciaAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
