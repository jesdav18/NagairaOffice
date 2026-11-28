
namespace Nagaira.Office.Features.Tareas.Application.Dtos;

public sealed record GuardarTareaDto(
    Guid OficinaId,
    Guid SolicitudId,
    Guid? TareaPadreId,
    Guid? AgenteId,
    string Nombre,
    string? Descripcion,
    int Prioridad,
    string Estado,
    DateTimeOffset? FechaFinalizacion);
