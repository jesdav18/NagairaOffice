
namespace Nagaira.Office.Features.Tareas.Application.Dtos;

public sealed record TareaDto(
    Guid Id,
    Guid OficinaId,
    Guid SolicitudId,
    Guid? TareaPadreId,
    Guid? AgenteId,
    string Nombre,
    string? Descripcion,
    int Prioridad,
    string Estado,
    bool Activo,
    DateTimeOffset FechaRegistro,
    DateTimeOffset? FechaModificacion,
    DateTimeOffset? FechaFinalizacion);
