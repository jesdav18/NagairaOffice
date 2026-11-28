
namespace Nagaira.Office.Features.Ejecuciones.Application.Dtos;

public sealed record EjecucionDto(
    Guid Id,
    Guid OficinaId,
    Guid AgenteId,
    Guid? TareaId,
    string Estado,
    bool Activo,
    DateTimeOffset FechaHoraInicio,
    string? CheckpointReferencia,
    DateTimeOffset? FechaHoraReanudacion,
    DateTimeOffset? FechaHoraFin);
