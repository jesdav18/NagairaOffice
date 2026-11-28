
namespace Nagaira.Office.Features.Conversaciones.Application.Dtos;

public sealed record GuardarConversacionDto(
    Guid OficinaId,
    Guid? SolicitudId,
    string Estado);
