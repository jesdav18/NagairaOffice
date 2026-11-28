using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Solicitudes.Application.Dtos;
using Nagaira.Office.Features.Solicitudes.Application.Interfaces;
using Nagaira.Office.Features.Solicitudes.Application.Services.Interfaces;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Repositories;
using Nagaira.Office.Features.Solicitudes.Domain.Services.Interfaces;

namespace Nagaira.Office.Features.Solicitudes.Application.Services;

public sealed class SolicitudAppService(
    ISolicitudDomainService domainService,
    ISolicitudRepository repository,
    ISolicitudMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Solicitud, Guid, SolicitudDatos, GuardarSolicitudDto, SolicitudDto>(
        domainService, repository, mapper, escritura), ISolicitudAppService
{
}
