using Nagaira.Office.Features.Ejecuciones.Application.Dtos;
using Nagaira.Office.Features.Ejecuciones.Application.Interfaces;
using Nagaira.Office.Features.Ejecuciones.Application.Services.Interfaces;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Repositories;
using Nagaira.Office.Features.Ejecuciones.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Ejecuciones.Application.Services;

public sealed class EjecucionAppService(
    IEjecucionDomainService domainService,
    IEjecucionRepository repository,
    IEjecucionMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Ejecucion, Guid, EjecucionDatos, GuardarEjecucionDto, EjecucionDto>(
        domainService, repository, mapper, escritura), IEjecucionAppService
{
}
