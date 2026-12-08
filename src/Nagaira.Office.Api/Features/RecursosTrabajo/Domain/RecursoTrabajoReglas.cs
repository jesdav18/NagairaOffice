using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
namespace Nagaira.Office.Features.RecursosTrabajo.Domain;

public sealed class RecursoTrabajoReglas(IntegridadReferencias referencias) : IReglasConfiguracion<RecursoTrabajo>
{
    public async Task ValidarAsync(RecursoTrabajo entidad, CancellationToken ct)
    {
        if (entidad.CredencialId.HasValue)
        {
            await referencias.ExigirAsync<ProveedorCredencial>(x => x.Id == entidad.CredencialId && x.OficinaId == entidad.OficinaId,
                "CredencialId", ct, !entidad.Activo);
        }
        if (entidad.EntornoEjecucionId.HasValue)
        {
            await referencias.ExigirAsync<EntornoEjecucion>(x => x.Id == entidad.EntornoEjecucionId && x.OficinaId == entidad.OficinaId && (!entidad.Activo || x.Activo),
                "EntornoEjecucionId", ct, !entidad.Activo);
        }
        if (entidad.AgentePropietarioId.HasValue)
        {
            await referencias.ExigirAsync<Agente>(x => x.Id == entidad.AgentePropietarioId && x.OficinaId == entidad.OficinaId,
                "AgentePropietarioId", ct, !entidad.Activo);
        }
        await referencias.ExigirUnicoAsync<RecursoTrabajo>(x => x.Id != entidad.Id && x.OficinaId == entidad.OficinaId && x.Codigo == entidad.Codigo,
            "Ya existe una configuracion con ese codigo o version.", ct);
    }
}
