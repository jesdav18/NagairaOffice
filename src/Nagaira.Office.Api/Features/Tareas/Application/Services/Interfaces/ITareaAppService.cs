using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Tareas.Application.Dtos;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Tareas.Application.Services.Interfaces;

public interface ITareaAppService : IRegistroAppService<Guid, GuardarTareaDto, TareaDto>
{
}
