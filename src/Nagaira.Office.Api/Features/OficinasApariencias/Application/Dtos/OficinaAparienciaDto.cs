
namespace Nagaira.Office.Features.OficinasApariencias.Application.Dtos;

public sealed record OficinaAparienciaDto(
    Guid Id,
    Guid OficinaId,
    string Nombre,
    string Configuracion,
    bool Activo,
    DateTimeOffset FechaCreacion,
    DateTimeOffset? FechaModificacion);
