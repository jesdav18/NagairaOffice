using System.Data;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Shared.Infrastructure;

public sealed class EscrituraTransaccional(OfficeDbContext context) : IEscrituraTransaccional
{
    public async Task<TResult> EjecutarAsync<TResult>(Func<Task<TResult>> operacion, CancellationToken cancellationToken)
    {
        await using var transaction = await context.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

        try
        {
            var resultado = await operacion();
            await transaction.CommitAsync(cancellationToken);
            return resultado;
        }
        catch
        {
            context.ChangeTracker.Clear();
            throw;
        }
    }
}
