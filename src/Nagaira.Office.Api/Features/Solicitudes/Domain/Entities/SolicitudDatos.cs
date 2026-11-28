
namespace Nagaira.Office.Features.Solicitudes.Domain.Entities;

public sealed record SolicitudDatos(
    Guid OficinaId,
    Guid? AgenteOrquestadorId,
    string Titulo,
    string? Descripcion,
    string Estado);
