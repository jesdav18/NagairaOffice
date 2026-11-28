
namespace Nagaira.Office.Features.Artefactos.Application.Dtos;

public sealed record GuardarArtefactoDto(
    Guid OficinaId,
    Guid? SolicitudId,
    Guid? TareaId,
    Guid? EjecucionId,
    string Nombre,
    string Tipo,
    string Ubicacion);
