using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Application;

public sealed class InvocacionHerramientaAppService(MotorHerramientas motor, IAccesoCatalogo acceso)
{
    public async Task<InvocacionHerramienta> EjecutarAsync(Guid oficina, SolicitarHerramienta pedido, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        return await motor.EjecutarAsync(oficina, pedido, ct);
    }

    public async Task<InvocacionHerramienta> ReintentarAsync(Guid oficina, Guid id, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        return await motor.ReintentarAsync(oficina, id, ct);
    }

    public async Task<IReadOnlyList<InvocacionHerramienta>> ListarAsync(Guid oficina, Guid ejecucion, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        return await motor.ListarAsync(oficina, ejecucion, ct);
    }

    public async Task DecidirAsync(Guid oficina, Guid id, Guid usuario, bool aprobar, CancellationToken ct, string? motivo = null)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        await motor.DecidirAsync(oficina, id, usuario, aprobar, ct, motivo);
    }
}
