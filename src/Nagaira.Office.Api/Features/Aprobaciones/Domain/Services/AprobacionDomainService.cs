using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Repositories;
using Nagaira.Office.Features.Aprobaciones.Domain.Services.Interfaces;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Aprobaciones.Domain.Services;

public sealed class AprobacionDomainService(
    IAprobacionRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<Aprobacion, Guid, AprobacionDatos>(repository, timeProvider), IAprobacionDomainService
{
    protected override Aprobacion CrearEntidad(AprobacionDatos datos, DateTimeOffset fecha)
    {
        return Aprobacion.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Aprobacion entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        if (entidad.TareaId is not null)
        {
            await referencias.ExigirAsync<Tarea>(registro => registro.Id == entidad.TareaId && registro.OficinaId == entidad.OficinaId, "TareaId", cancellationToken);
        }

        if (entidad.EjecucionId is not null)
        {
            await referencias.ExigirAsync<Ejecucion>(registro => registro.Id == entidad.EjecucionId && registro.OficinaId == entidad.OficinaId && (entidad.TareaId == null || registro.TareaId == entidad.TareaId), "EjecucionId", cancellationToken);
        }

        await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteSolicitanteId && registro.OficinaId == entidad.OficinaId, "AgenteSolicitanteId", cancellationToken);
        if (entidad.AgenteAprobadorId is not null)
        {
            await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteAprobadorId && registro.OficinaId == entidad.OficinaId, "AgenteAprobadorId", cancellationToken);
        }

    }
}
