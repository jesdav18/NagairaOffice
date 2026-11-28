
namespace Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;

public sealed record ConversacionParticipanteDatos(
    Guid OficinaId,
    Guid ConversacionId,
    Guid AgenteId);
