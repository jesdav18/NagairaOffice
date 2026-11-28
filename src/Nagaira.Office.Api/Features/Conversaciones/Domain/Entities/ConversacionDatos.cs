
namespace Nagaira.Office.Features.Conversaciones.Domain.Entities;

public sealed record ConversacionDatos(
    Guid OficinaId,
    Guid? SolicitudId,
    string Estado);
