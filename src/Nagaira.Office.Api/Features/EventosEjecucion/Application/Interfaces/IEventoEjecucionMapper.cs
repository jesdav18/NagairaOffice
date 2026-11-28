using Nagaira.Office.Features.EventosEjecucion.Application.Dtos;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.EventosEjecucion.Application.Interfaces;

public interface IEventoEjecucionMapper : IRegistroMapper<EventoEjecucion, GuardarEventoEjecucionDto, EventoEjecucionDatos, EventoEjecucionDto>
{
}
