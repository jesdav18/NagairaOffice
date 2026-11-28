using Nagaira.Office.Features.ConversacionesParticipantes.Application.Dtos;
using Nagaira.Office.Features.ConversacionesParticipantes.Application.Interfaces;
using Nagaira.Office.Features.ConversacionesParticipantes.Application.Services.Interfaces;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Repositories;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Application.Services;

public sealed class ConversacionParticipanteAppService(
    IConversacionParticipanteDomainService domainService,
    IConversacionParticipanteRepository repository,
    IConversacionParticipanteMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<ConversacionParticipante, ConversacionParticipanteClave, ConversacionParticipanteDatos, GuardarConversacionParticipanteDto, ConversacionParticipanteDto>(
        domainService, repository, mapper, escritura), IConversacionParticipanteAppService
{
}
