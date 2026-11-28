
namespace Nagaira.Office.Features.Agentes.Application.Dtos;

public sealed record AgenteDto(
    Guid Id,
    Guid OficinaId,
    Guid? PoliticaEnrutamientoId,
    Guid? UsuarioId,
    string Nombre,
    string? Descripcion,
    string Tipo,
    string Instrucciones,
    bool Activo,
    DateTimeOffset FechaCreacion,
    DateTimeOffset? FechaModificacion);
