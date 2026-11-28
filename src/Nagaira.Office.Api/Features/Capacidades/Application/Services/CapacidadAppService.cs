using Nagaira.Office.Features.Capacidades.Application.Dtos;
using Nagaira.Office.Features.Capacidades.Application.Interfaces;
using Nagaira.Office.Features.Capacidades.Application.Services.Interfaces;
using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.Capacidades.Domain.Repositories;
using Nagaira.Office.Features.Capacidades.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Capacidades.Application.Services;

public sealed class CapacidadAppService(
    ICapacidadDomainService domainService,
    ICapacidadRepository repository,
    ICapacidadMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Capacidad, Guid, CapacidadDatos, GuardarCapacidadDto, CapacidadDto>(
        domainService, repository, mapper, escritura), ICapacidadAppService
{
}
