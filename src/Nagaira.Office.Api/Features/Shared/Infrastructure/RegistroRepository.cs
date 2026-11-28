using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Shared.Infrastructure;

public abstract class RegistroRepository<TEntity, TKey, TDatos>(OfficeDbContext context)
    : IRegistroRepository<TEntity, TKey>
    where TEntity : class, IRegistro<TKey, TDatos>
{
    protected abstract Expression<Func<TEntity, bool>> FiltrarClave(TKey clave);

    public Task<TEntity?> ObtenerAsync(TKey clave, CancellationToken cancellationToken)
    {
        return context.Set<TEntity>().SingleOrDefaultAsync(FiltrarClave(clave), cancellationToken);
    }

    public async Task<IReadOnlyList<TEntity>> ListarAsync(CancellationToken cancellationToken)
    {
        return await context.Set<TEntity>().AsNoTracking().ToListAsync(cancellationToken);
    }

    public async Task AgregarAsync(TEntity entidad, CancellationToken cancellationToken)
    {
        await context.Set<TEntity>().AddAsync(entidad, cancellationToken);
    }

    public Task EliminarAsync(TEntity entidad, CancellationToken cancellationToken)
    {
        if (!entidad.BajaLogica)
        {
            context.Set<TEntity>().Remove(entidad);
        }

        return Task.CompletedTask;
    }

    public async Task GuardarAsync(CancellationToken cancellationToken)
    {
        await context.SaveChangesAsync(cancellationToken);
    }
}
