namespace Nagaira.Office.Features.Oficinas.Application.Dtos;

public sealed record OficinaDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    bool Activo,
    Guid? PoliticaEnrutamientoId,
    Guid? AgenteOrquestadorId,
    DateTimeOffset FechaCreacion,
    DateTimeOffset? FechaModificacion);
