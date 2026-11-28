
namespace Nagaira.Office.Features.Aprobaciones.Application.Dtos;

public sealed record AprobacionDto(
    Guid Id,
    Guid OficinaId,
    Guid? TareaId,
    Guid? EjecucionId,
    Guid AgenteSolicitanteId,
    Guid? AgenteAprobadorId,
    string Accion,
    string? Motivo,
    string Estado,
    DateTimeOffset FechaSolicitud,
    DateTimeOffset? FechaDecision);
