using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Tareas.Domain.Repositories;

public interface ITareaRepository : IRegistroRepository<Tarea, Guid>
{
}
