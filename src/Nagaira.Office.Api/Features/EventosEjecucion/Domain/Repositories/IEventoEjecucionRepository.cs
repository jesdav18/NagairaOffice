using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.EventosEjecucion.Domain.Repositories;

public interface IEventoEjecucionRepository : IRegistroRepository<EventoEjecucion, Guid>
{
}
