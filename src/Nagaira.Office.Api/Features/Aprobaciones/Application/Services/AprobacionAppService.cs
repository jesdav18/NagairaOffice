using Nagaira.Office.Features.Aprobaciones.Application.Dtos;
using Nagaira.Office.Features.Aprobaciones.Application.Interfaces;
using Nagaira.Office.Features.Aprobaciones.Application.Services.Interfaces;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Repositories;
using Nagaira.Office.Features.Aprobaciones.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Aprobaciones.Application.Services;

public sealed class AprobacionAppService(
    IAprobacionDomainService domainService,
    IAprobacionRepository repository,
    IAprobacionMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Aprobacion, Guid, AprobacionDatos, GuardarAprobacionDto, AprobacionDto>(
        domainService, repository, mapper, escritura), IAprobacionAppService
{
}
