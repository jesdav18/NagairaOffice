
namespace Nagaira.Office.Features.Memorias.Application.Dtos;

public sealed record MemoriaDto(
    Guid Id,
    Guid OficinaId,
    Guid? AgenteId,
    Guid? SolicitudId,
    string Contenido,
    string Tipo,
    bool Activo,
    DateTimeOffset FechaRegistro,
    DateTimeOffset? FechaModificacion);
