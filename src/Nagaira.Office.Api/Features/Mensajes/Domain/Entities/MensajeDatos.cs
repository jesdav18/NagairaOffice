
namespace Nagaira.Office.Features.Mensajes.Domain.Entities;

public sealed record MensajeDatos(
    Guid ConversacionId,
    Guid? AgenteEmisorId,
    string Contenido);
