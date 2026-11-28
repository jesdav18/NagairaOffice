namespace Nagaira.Office.Features.Oficinas.Application.Dtos;

public sealed record GuardarOficinaDto(
    string Nombre,
    string? Descripcion,
    Guid? PoliticaEnrutamientoId = null,
    Guid? AgenteOrquestadorId = null);
