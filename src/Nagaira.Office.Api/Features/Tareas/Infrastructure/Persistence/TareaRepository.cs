using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Repositories;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Tareas.Infrastructure.Persistence;

public sealed class TareaRepository(OfficeDbContext context)
    : RegistroRepository<Tarea, Guid, TareaDatos>(context), ITareaRepository
{
    protected override Expression<Func<Tarea, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
