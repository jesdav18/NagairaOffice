using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Tareas.Domain.Services.Interfaces;

public interface ITareaDomainService : IRegistroDomainService<Tarea, Guid, TareaDatos>
{
}
