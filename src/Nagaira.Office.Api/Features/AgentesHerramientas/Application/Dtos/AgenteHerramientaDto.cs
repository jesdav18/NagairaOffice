
namespace Nagaira.Office.Features.AgentesHerramientas.Application.Dtos;

public sealed record AgenteHerramientaDto(
    Guid OficinaId,
    Guid AgenteId,
    Guid HerramientaId,
    bool Activo,
    DateTimeOffset FechaRegistro,
    DateTimeOffset? FechaModificacion);
