using Nagaira.Office.Features.Mensajes.Application.Dtos;
using Nagaira.Office.Features.Mensajes.Application.Interfaces;
using Nagaira.Office.Features.Mensajes.Application.Services.Interfaces;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Repositories;
using Nagaira.Office.Features.Mensajes.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Mensajes.Application.Services;

public sealed class MensajeAppService(
    IMensajeDomainService domainService,
    IMensajeRepository repository,
    IMensajeMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Mensaje, Guid, MensajeDatos, GuardarMensajeDto, MensajeDto>(
        domainService, repository, mapper, escritura), IMensajeAppService
{
}
