using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Presupuestos.Domain;
using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Presupuestos.Application;

public sealed record ConfigurarPresupuesto(long Revision, DatosPresupuesto Datos);

public interface IPresupuestosAppService
{
    Task<IReadOnlyList<PoliticaPresupuesto>> ListarAsync(Guid oficina, CancellationToken ct);
    Task<PoliticaPresupuesto> ConfigurarAsync(Guid oficina, Guid clave,
        ConfigurarPresupuesto cambio, CancellationToken ct);
}

public sealed class PresupuestosAppService(IPresupuestosRepository repository,
    IReglasPresupuesto reglas, IAccesoCatalogo acceso, IEscrituraTransaccional escritura,
    TimeProvider reloj) : IPresupuestosAppService
{
    public async Task<IReadOnlyList<PoliticaPresupuesto>> ListarAsync(Guid oficina, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        return await repository.ListarAsync(oficina, ct);
    }

    public async Task<PoliticaPresupuesto> ConfigurarAsync(Guid oficina, Guid clave,
        ConfigurarPresupuesto cambio, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        return await escritura.EjecutarAsync(async () =>
        {
            await repository.BloquearAsync(oficina, ct);
            var anteriores = await repository.ListarAsync(oficina, ct);
            var vigente = anteriores.SingleOrDefault(x => x.ClavePolitica == clave && x.Vigente);
            ReglasRegistro.Requerir((vigente?.Revision ?? 0) == cambio.Revision,
                "La politica cambio. Actualiza la configuracion antes de guardar.");
            var nueva = PoliticaPresupuesto.Crear(oficina, clave, cambio.Revision + 1,
                cambio.Datos, reloj.GetUtcNow());
            await reglas.ValidarAsync(nueva, ct);
            vigente?.Sustituir();
            await repository.GuardarAsync(null, ct);
            await repository.GuardarAsync(nueva, ct);
            return nueva;
        }, ct);
    }
}
