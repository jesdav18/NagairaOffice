using Nagaira.Office.Features.ConversacionesParticipantes.Application.Dtos;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Application.Interfaces;

public interface IConversacionParticipanteMapper : IRegistroMapper<ConversacionParticipante, GuardarConversacionParticipanteDto, ConversacionParticipanteDatos, ConversacionParticipanteDto>
{
}
