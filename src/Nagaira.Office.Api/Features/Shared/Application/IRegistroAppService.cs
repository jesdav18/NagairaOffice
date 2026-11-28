namespace Nagaira.Office.Features.Shared.Application;

public interface IRegistroAppService<in TKey, in TRequest, TResponse>
{
    Task<TResponse> CrearAsync(TRequest solicitud, CancellationToken cancellationToken);

    Task<TResponse> ObtenerAsync(TKey clave, CancellationToken cancellationToken);

    Task<IReadOnlyList<TResponse>> ListarAsync(CancellationToken cancellationToken);

    Task<TResponse> ActualizarAsync(TKey clave, TRequest solicitud, CancellationToken cancellationToken);

    Task EliminarAsync(TKey clave, CancellationToken cancellationToken);
}
