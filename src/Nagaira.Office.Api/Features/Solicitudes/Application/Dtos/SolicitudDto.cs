
namespace Nagaira.Office.Features.Solicitudes.Application.Dtos;

public sealed record SolicitudDto(
    Guid Id,
    Guid OficinaId,
    Guid? AgenteOrquestadorId,
    string Titulo,
    string? Descripcion,
    bool Activo,
    string Estado,
    DateTimeOffset FechaRegistro,
    DateTimeOffset? FechaModificacion);
