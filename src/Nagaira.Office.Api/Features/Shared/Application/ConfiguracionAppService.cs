using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Shared.Application;

public sealed record GuardarConfiguracion<T>(long Revision, bool Activo, T Datos);

public sealed class ConfiguracionAppService<T, TDatos>(
    IConfiguracionRepository<T> repository,
    IReglasConfiguracion<T> reglas,
    IAccesoCatalogo acceso,
    IEscrituraTransaccional escritura,
    TimeProvider reloj)
    where T : class, IConfiguracionOficina<T, TDatos>
{
    public async Task<IReadOnlyList<T>> ListarAsync(Guid oficina, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        return await repository.ListarAsync(oficina, ct);
    }

    public async Task<T> GuardarAsync(Guid oficina, Guid id, GuardarConfiguracion<TDatos> solicitud, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        ReglasRegistro.Requerir(id != Guid.Empty, "Identificador obligatorio.");
        return await escritura.EjecutarAsync(async () =>
        {
            var entidad = await repository.ObtenerAsync(oficina, id, ct);
            if (entidad is null)
            {
                ReglasRegistro.Requerir(solicitud.Revision == 0, "El registro no existe en esta oficina.");
                entidad = T.Crear(oficina, id, solicitud.Datos, reloj.GetUtcNow());
                if (!solicitud.Activo)
                {
                    entidad.Actualizar(solicitud.Datos, entidad.Revision, false, reloj.GetUtcNow());
                }
                await repository.AgregarAsync(entidad, ct);
            }
            else
            {
                entidad.Actualizar(solicitud.Datos, solicitud.Revision, solicitud.Activo, reloj.GetUtcNow());
            }
            await reglas.ValidarAsync(entidad, ct);
            await repository.GuardarAsync(ct);
            return entidad;
        }, ct);
    }
}
