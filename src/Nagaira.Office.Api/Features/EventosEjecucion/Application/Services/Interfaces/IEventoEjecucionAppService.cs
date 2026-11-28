using Nagaira.Office.Features.EventosEjecucion.Application.Dtos;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.EventosEjecucion.Application.Services.Interfaces;

public interface IEventoEjecucionAppService : IRegistroAppService<Guid, GuardarEventoEjecucionDto, EventoEjecucionDto>
{
}
