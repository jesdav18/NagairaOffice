using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Shared.Infrastructure;

public sealed class IntegridadRepository(OfficeDbContext context) : IIntegridadRepository
{
    public Task<bool> ExisteAsync<TEntity>(Expression<Func<TEntity, bool>> filtro, CancellationToken cancellationToken, bool incluirInactivos = false)
        where TEntity : class
    {
        return Consultar<TEntity>(incluirInactivos).AnyAsync(filtro, cancellationToken);
    }

    public Task<TEntity?> ObtenerAsync<TEntity>(Expression<Func<TEntity, bool>> filtro, CancellationToken cancellationToken)
        where TEntity : class
    {
        return context.Set<TEntity>().AsNoTracking().SingleOrDefaultAsync(filtro, cancellationToken);
    }

    public async Task<IReadOnlyList<TEntity>> ListarAsync<TEntity>(Expression<Func<TEntity, bool>> filtro, CancellationToken cancellationToken, bool incluirInactivos = false)
        where TEntity : class
    {
        return await Consultar<TEntity>(incluirInactivos).Where(filtro).ToListAsync(cancellationToken);
    }

    private IQueryable<TEntity> Consultar<TEntity>(bool incluirInactivos) where TEntity : class
    {
        var consulta = context.Set<TEntity>().AsNoTracking();
        return incluirInactivos ? consulta.IgnoreQueryFilters() : consulta;
    }
}
