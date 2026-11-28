using Nagaira.Office.Features.DependenciasTareas.Application.Dtos;
using Nagaira.Office.Features.DependenciasTareas.Application.Interfaces;
using Nagaira.Office.Features.DependenciasTareas.Application.Services.Interfaces;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Repositories;
using Nagaira.Office.Features.DependenciasTareas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.DependenciasTareas.Application.Services;

public sealed class DependenciaTareaAppService(
    IDependenciaTareaDomainService domainService,
    IDependenciaTareaRepository repository,
    IDependenciaTareaMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<DependenciaTarea, DependenciaTareaClave, DependenciaTareaDatos, GuardarDependenciaTareaDto, DependenciaTareaDto>(
        domainService, repository, mapper, escritura), IDependenciaTareaAppService
{
}
