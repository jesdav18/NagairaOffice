namespace Nagaira.Office.Features.Shared.Domain;

public interface IRegistroDomainService<TEntity, in TKey, in TDatos>
{
    Task<TEntity> CrearAsync(TDatos datos, CancellationToken cancellationToken);

    Task<TEntity> ObtenerAsync(TKey clave, CancellationToken cancellationToken);

    Task ActualizarAsync(TEntity entidad, TDatos datos, CancellationToken cancellationToken);

    Task PrepararBajaAsync(TEntity entidad, CancellationToken cancellationToken);
}
