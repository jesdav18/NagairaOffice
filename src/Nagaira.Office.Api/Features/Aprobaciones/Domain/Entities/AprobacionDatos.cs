
namespace Nagaira.Office.Features.Aprobaciones.Domain.Entities;

public sealed record AprobacionDatos(
    Guid OficinaId,
    Guid? TareaId,
    Guid? EjecucionId,
    Guid AgenteSolicitanteId,
    Guid? AgenteAprobadorId,
    string Accion,
    string? Motivo,
    string Estado,
    DateTimeOffset? FechaDecision);
