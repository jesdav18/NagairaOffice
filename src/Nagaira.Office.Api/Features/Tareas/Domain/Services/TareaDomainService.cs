using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Repositories;
using Nagaira.Office.Features.Tareas.Domain.Services.Interfaces;

namespace Nagaira.Office.Features.Tareas.Domain.Services;

public sealed class TareaDomainService(
    ITareaRepository repository,
    IntegridadReferencias referencias,
    IntegridadGrafoTareas grafos,
    TimeProvider timeProvider)
    : RegistroDomainService<Tarea, Guid, TareaDatos>(repository, timeProvider), ITareaDomainService
{
    protected override Tarea CrearEntidad(TareaDatos datos, DateTimeOffset fecha)
    {
        return Tarea.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Tarea entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        await referencias.ExigirAsync<Solicitud>(registro => registro.Id == entidad.SolicitudId && registro.OficinaId == entidad.OficinaId, "SolicitudId", cancellationToken);
        if (entidad.TareaPadreId is not null)
        {
            await referencias.ExigirAsync<Tarea>(registro => registro.Id == entidad.TareaPadreId && registro.OficinaId == entidad.OficinaId && registro.SolicitudId == entidad.SolicitudId, "TareaPadreId", cancellationToken);
        }

        if (entidad.AgenteId is not null)
        {
            await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteId && registro.OficinaId == entidad.OficinaId, "AgenteId", cancellationToken);
        }

        await grafos.ValidarPadreAsync(entidad, cancellationToken);
    }
}
