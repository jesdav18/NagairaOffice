
namespace Nagaira.Office.Features.ConversacionesParticipantes.Application.Dtos;

public sealed record GuardarConversacionParticipanteDto(
    Guid OficinaId,
    Guid ConversacionId,
    Guid AgenteId);
