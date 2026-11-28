using Nagaira.Office.Features.Conversaciones.Application.Dtos;
using Nagaira.Office.Features.Conversaciones.Application.Interfaces;
using Nagaira.Office.Features.Conversaciones.Application.Services.Interfaces;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Repositories;
using Nagaira.Office.Features.Conversaciones.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Conversaciones.Application.Services;

public sealed class ConversacionAppService(
    IConversacionDomainService domainService,
    IConversacionRepository repository,
    IConversacionMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Conversacion, Guid, ConversacionDatos, GuardarConversacionDto, ConversacionDto>(
        domainService, repository, mapper, escritura), IConversacionAppService
{
}
