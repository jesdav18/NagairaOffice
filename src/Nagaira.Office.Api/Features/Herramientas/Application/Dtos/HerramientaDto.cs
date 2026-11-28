
namespace Nagaira.Office.Features.Herramientas.Application.Dtos;

public sealed record HerramientaDto(
    Guid Id,
    Guid? OficinaId,
    string Nombre,
    string? Descripcion,
    string Codigo,
    string Tipo,
    string Configuracion,
    bool Activo,
    DateTimeOffset FechaCreacion,
    DateTimeOffset? FechaModificacion);
