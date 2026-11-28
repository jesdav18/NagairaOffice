using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.EventosEjecucion.Domain.Services.Interfaces;

public interface IEventoEjecucionDomainService : IRegistroDomainService<EventoEjecucion, Guid, EventoEjecucionDatos>
{
}
