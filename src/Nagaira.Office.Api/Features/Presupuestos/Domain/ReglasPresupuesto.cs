using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Presupuestos.Domain;

public interface IReglasPresupuesto
{
    Task ValidarAsync(PoliticaPresupuesto politica, CancellationToken ct);
}

public sealed class ReglasPresupuesto(IntegridadReferencias referencias) : IReglasPresupuesto
{
    public async Task ValidarAsync(PoliticaPresupuesto politica, CancellationToken ct)
    {
        await referencias.ExigirAsync<Oficina>(x => x.Id == politica.OficinaId, "Oficina", ct);
        if (politica.AgenteId.HasValue)
        {
            await referencias.ExigirAsync<Agente>(x => x.Id == politica.AgenteId
                && x.OficinaId == politica.OficinaId, "Agente", ct);
        }

        if (politica.SolicitudId.HasValue)
        {
            await referencias.ExigirAsync<Solicitud>(x => x.Id == politica.SolicitudId
                && x.OficinaId == politica.OficinaId, "Solicitud", ct);
        }
    }
}
