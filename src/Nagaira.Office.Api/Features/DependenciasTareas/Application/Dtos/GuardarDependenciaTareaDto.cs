
namespace Nagaira.Office.Features.DependenciasTareas.Application.Dtos;

public sealed record GuardarDependenciaTareaDto(
    Guid OficinaId,
    Guid TareaId,
    Guid TareaPredecesoraId,
    string TipoDependencia,
    Guid SolicitudId);
