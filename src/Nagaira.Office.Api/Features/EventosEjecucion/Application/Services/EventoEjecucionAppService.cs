using Nagaira.Office.Features.EventosEjecucion.Application.Dtos;
using Nagaira.Office.Features.EventosEjecucion.Application.Interfaces;
using Nagaira.Office.Features.EventosEjecucion.Application.Services.Interfaces;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.EventosEjecucion.Domain.Repositories;
using Nagaira.Office.Features.EventosEjecucion.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.EventosEjecucion.Application.Services;

public sealed class EventoEjecucionAppService(
    IEventoEjecucionDomainService domainService,
    IEventoEjecucionRepository repository,
    IEventoEjecucionMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<EventoEjecucion, Guid, EventoEjecucionDatos, GuardarEventoEjecucionDto, EventoEjecucionDto>(
        domainService, repository, mapper, escritura), IEventoEjecucionAppService
{
}
