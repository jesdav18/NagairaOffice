
namespace Nagaira.Office.Features.Mensajes.Application.Dtos;

public sealed record GuardarMensajeDto(
    Guid ConversacionId,
    Guid? AgenteEmisorId,
    string Contenido);
