namespace Nagaira.Office.Features.Shared.Application;

public interface IRegistroMapper<in TEntity, in TRequest, out TDatos, out TResponse>
{
    TDatos MapearDatos(TRequest solicitud);

    TResponse MapearRespuesta(TEntity entidad);
}
