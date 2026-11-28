namespace Nagaira.Office.Features.Shared.Domain;

public interface IRegistroRepository<TEntity, in TKey>
{
    Task<TEntity?> ObtenerAsync(TKey clave, CancellationToken cancellationToken);

    Task<IReadOnlyList<TEntity>> ListarAsync(CancellationToken cancellationToken);

    Task AgregarAsync(TEntity entidad, CancellationToken cancellationToken);

    Task EliminarAsync(TEntity entidad, CancellationToken cancellationToken);

    Task GuardarAsync(CancellationToken cancellationToken);
}
