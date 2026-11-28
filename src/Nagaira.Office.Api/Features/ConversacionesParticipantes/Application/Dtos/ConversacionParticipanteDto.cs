
namespace Nagaira.Office.Features.ConversacionesParticipantes.Application.Dtos;

public sealed record ConversacionParticipanteDto(
    Guid OficinaId,
    Guid ConversacionId,
    Guid AgenteId,
    DateTimeOffset FechaIngreso,
    bool Activo);
