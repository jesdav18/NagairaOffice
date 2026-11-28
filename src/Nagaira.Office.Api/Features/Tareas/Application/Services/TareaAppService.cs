using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Tareas.Application.Dtos;
using Nagaira.Office.Features.Tareas.Application.Interfaces;
using Nagaira.Office.Features.Tareas.Application.Services.Interfaces;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Repositories;
using Nagaira.Office.Features.Tareas.Domain.Services.Interfaces;

namespace Nagaira.Office.Features.Tareas.Application.Services;

public sealed class TareaAppService(
    ITareaDomainService domainService,
    ITareaRepository repository,
    ITareaMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Tarea, Guid, TareaDatos, GuardarTareaDto, TareaDto>(
        domainService, repository, mapper, escritura), ITareaAppService
{
}
