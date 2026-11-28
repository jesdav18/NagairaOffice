using Nagaira.Office.Features.ConversacionesParticipantes.Application.Dtos;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Application.Services.Interfaces;

public interface IConversacionParticipanteAppService : IRegistroAppService<ConversacionParticipanteClave, GuardarConversacionParticipanteDto, ConversacionParticipanteDto>
{
}
