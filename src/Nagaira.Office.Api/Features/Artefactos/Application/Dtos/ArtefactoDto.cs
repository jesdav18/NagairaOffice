
namespace Nagaira.Office.Features.Artefactos.Application.Dtos;

public sealed record ArtefactoDto(
    Guid Id,
    Guid OficinaId,
    Guid? SolicitudId,
    Guid? TareaId,
    Guid? EjecucionId,
    string Nombre,
    string Tipo,
    string Ubicacion,
    DateTimeOffset FechaCreacion,
    bool Activo);
