namespace Nagaira.Office.Features.Shared.Domain;

public abstract class RegistroDomainService<TEntity, TKey, TDatos>(
    IRegistroRepository<TEntity, TKey> repository,
    TimeProvider timeProvider) : IRegistroDomainService<TEntity, TKey, TDatos>
    where TEntity : class, IRegistro<TKey, TDatos>
{
    public async Task<TEntity> CrearAsync(TDatos datos, CancellationToken cancellationToken)
    {
        var entidad = CrearEntidad(datos, timeProvider.GetUtcNow());
        await ValidarRelacionesAsync(entidad, cancellationToken);
        return entidad;
    }

    public async Task<TEntity> ObtenerAsync(TKey clave, CancellationToken cancellationToken)
    {
        return await repository.ObtenerAsync(clave, cancellationToken)
            ?? throw new ResourceNotFoundException("El registro no existe o está inactivo.");
    }

    public async Task ActualizarAsync(TEntity entidad, TDatos datos, CancellationToken cancellationToken)
    {
        entidad.Actualizar(datos, timeProvider.GetUtcNow());
        await ValidarRelacionesAsync(entidad, cancellationToken);
    }

    public virtual Task PrepararBajaAsync(TEntity entidad, CancellationToken cancellationToken)
    {
        entidad.DarDeBaja(timeProvider.GetUtcNow());
        return Task.CompletedTask;
    }

    protected abstract TEntity CrearEntidad(TDatos datos, DateTimeOffset fecha);

    protected abstract Task ValidarRelacionesAsync(TEntity entidad, CancellationToken cancellationToken);
}
