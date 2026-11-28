
namespace Nagaira.Office.Features.Tareas.Domain.Entities;

public sealed record TareaDatos(
    Guid OficinaId,
    Guid SolicitudId,
    Guid? TareaPadreId,
    Guid? AgenteId,
    string Nombre,
    string? Descripcion,
    int Prioridad,
    string Estado,
    DateTimeOffset? FechaFinalizacion);
