using Nagaira.Office.Features.EventosEjecucion.Application.Dtos;
using Nagaira.Office.Features.EventosEjecucion.Application.Interfaces;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;

namespace Nagaira.Office.Features.EventosEjecucion.Infrastructure.Mappers;

public sealed class EventoEjecucionMapper : IEventoEjecucionMapper
{
    public EventoEjecucionDatos MapearDatos(GuardarEventoEjecucionDto solicitud)
    {
        return new EventoEjecucionDatos(
            solicitud.EjecucionId,
            solicitud.Tipo,
            solicitud.Detalle);
    }

    public EventoEjecucionDto MapearRespuesta(EventoEjecucion entidad)
    {
        return new EventoEjecucionDto(
            entidad.Id,
            entidad.EjecucionId,
            entidad.Tipo,
            entidad.Detalle,
            entidad.FechaEvento);
    }
}
