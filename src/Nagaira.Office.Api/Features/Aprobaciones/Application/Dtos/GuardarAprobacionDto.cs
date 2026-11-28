
namespace Nagaira.Office.Features.Aprobaciones.Application.Dtos;

public sealed record GuardarAprobacionDto(
    Guid OficinaId,
    Guid? TareaId,
    Guid? EjecucionId,
    Guid AgenteSolicitanteId,
    Guid? AgenteAprobadorId,
    string Accion,
    string? Motivo,
    string Estado,
    DateTimeOffset? FechaDecision);
