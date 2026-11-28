using Nagaira.Office.Features.DependenciasTareas.Application.Dtos;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.DependenciasTareas.Application.Services.Interfaces;

public interface IDependenciaTareaAppService : IRegistroAppService<DependenciaTareaClave, GuardarDependenciaTareaDto, DependenciaTareaDto>
{
}
