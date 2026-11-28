
namespace Nagaira.Office.Features.AgentesModelos.Application.Dtos;

public sealed record AgenteModeloDto(
    Guid AgenteId,
    Guid ModeloId,
    bool Activo,
    bool Predeterminado,
    int Prioridad,
    DateTimeOffset FechaRegistro,
    DateTimeOffset? FechaModificacion);
