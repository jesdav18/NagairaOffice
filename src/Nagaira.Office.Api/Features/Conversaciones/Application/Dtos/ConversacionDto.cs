
namespace Nagaira.Office.Features.Conversaciones.Application.Dtos;

public sealed record ConversacionDto(
    Guid Id,
    Guid OficinaId,
    Guid? SolicitudId,
    DateTimeOffset FechaCreacion,
    DateTimeOffset? FechaModificacion,
    string Estado,
    bool Activo);
