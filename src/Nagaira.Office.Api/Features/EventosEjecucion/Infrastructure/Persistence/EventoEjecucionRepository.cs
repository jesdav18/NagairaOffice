using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.EventosEjecucion.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.EventosEjecucion.Infrastructure.Persistence;

public sealed class EventoEjecucionRepository(OfficeDbContext context)
    : RegistroRepository<EventoEjecucion, Guid, EventoEjecucionDatos>(context), IEventoEjecucionRepository
{
    protected override Expression<Func<EventoEjecucion, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
