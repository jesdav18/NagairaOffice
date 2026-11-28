
namespace Nagaira.Office.Features.Ejecuciones.Domain.Entities;

public sealed record EjecucionDatos(
    Guid OficinaId,
    Guid AgenteId,
    Guid? TareaId,
    string Estado,
    string? CheckpointReferencia,
    DateTimeOffset? FechaHoraReanudacion,
    DateTimeOffset? FechaHoraFin);
