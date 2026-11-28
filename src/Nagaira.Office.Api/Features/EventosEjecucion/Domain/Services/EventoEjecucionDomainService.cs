using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.EventosEjecucion.Domain.Repositories;
using Nagaira.Office.Features.EventosEjecucion.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.EventosEjecucion.Domain.Services;

public sealed class EventoEjecucionDomainService(
    IEventoEjecucionRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<EventoEjecucion, Guid, EventoEjecucionDatos>(repository, timeProvider), IEventoEjecucionDomainService
{
    protected override EventoEjecucion CrearEntidad(EventoEjecucionDatos datos, DateTimeOffset fecha)
    {
        return EventoEjecucion.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(EventoEjecucion entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Ejecucion>(registro => registro.Id == entidad.EjecucionId, "EjecucionId", cancellationToken);
    }
}
