using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Shared.Application;

public class RegistroAppService<TEntity, TKey, TDatos, TRequest, TResponse>(
    IRegistroDomainService<TEntity, TKey, TDatos> domainService,
    IRegistroRepository<TEntity, TKey> repository,
    IRegistroMapper<TEntity, TRequest, TDatos, TResponse> mapper,
    IEscrituraTransaccional escritura) : IRegistroAppService<TKey, TRequest, TResponse>
{
    public Task<TResponse> CrearAsync(TRequest solicitud, CancellationToken cancellationToken)
    {
        return escritura.EjecutarAsync(async () =>
        {
            var entidad = await domainService.CrearAsync(mapper.MapearDatos(solicitud), cancellationToken);
            await repository.AgregarAsync(entidad, cancellationToken);
            await repository.GuardarAsync(cancellationToken);
            return mapper.MapearRespuesta(entidad);
        }, cancellationToken);
    }

    public async Task<TResponse> ObtenerAsync(TKey clave, CancellationToken cancellationToken)
    {
        return mapper.MapearRespuesta(await domainService.ObtenerAsync(clave, cancellationToken));
    }

    public async Task<IReadOnlyList<TResponse>> ListarAsync(CancellationToken cancellationToken)
    {
        var entidades = await repository.ListarAsync(cancellationToken);
        return entidades.Select(mapper.MapearRespuesta).ToArray();
    }

    public Task<TResponse> ActualizarAsync(TKey clave, TRequest solicitud, CancellationToken cancellationToken)
    {
        return escritura.EjecutarAsync(async () =>
        {
            var entidad = await domainService.ObtenerAsync(clave, cancellationToken);
            await domainService.ActualizarAsync(entidad, mapper.MapearDatos(solicitud), cancellationToken);
            await repository.GuardarAsync(cancellationToken);
            return mapper.MapearRespuesta(entidad);
        }, cancellationToken);
    }

    public async Task EliminarAsync(TKey clave, CancellationToken cancellationToken)
    {
        await escritura.EjecutarAsync(async () =>
        {
            var entidad = await domainService.ObtenerAsync(clave, cancellationToken);
            await domainService.PrepararBajaAsync(entidad, cancellationToken);
            await repository.EliminarAsync(entidad, cancellationToken);
            await repository.GuardarAsync(cancellationToken);
            return true;
        }, cancellationToken);
    }
}
