
namespace Nagaira.Office.Features.Mensajes.Application.Dtos;

public sealed record MensajeDto(
    Guid Id,
    Guid ConversacionId,
    Guid? AgenteEmisorId,
    string Contenido,
    DateTimeOffset FechaEnvio,
    bool Activo);
