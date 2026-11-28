using System.Linq.Expressions;

namespace Nagaira.Office.Features.Shared.Domain;

public interface IIntegridadRepository
{
    Task<bool> ExisteAsync<TEntity>(Expression<Func<TEntity, bool>> filtro, CancellationToken cancellationToken, bool incluirInactivos = false)
        where TEntity : class;

    Task<TEntity?> ObtenerAsync<TEntity>(Expression<Func<TEntity, bool>> filtro, CancellationToken cancellationToken)
        where TEntity : class;

    Task<IReadOnlyList<TEntity>> ListarAsync<TEntity>(Expression<Func<TEntity, bool>> filtro, CancellationToken cancellationToken, bool incluirInactivos = false)
        where TEntity : class;
}
