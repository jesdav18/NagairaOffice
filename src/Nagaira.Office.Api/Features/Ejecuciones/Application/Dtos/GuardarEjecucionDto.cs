
namespace Nagaira.Office.Features.Ejecuciones.Application.Dtos;

public sealed record GuardarEjecucionDto(
    Guid OficinaId,
    Guid AgenteId,
    Guid? TareaId,
    string Estado,
    string? CheckpointReferencia,
    DateTimeOffset? FechaHoraReanudacion,
    DateTimeOffset? FechaHoraFin);
