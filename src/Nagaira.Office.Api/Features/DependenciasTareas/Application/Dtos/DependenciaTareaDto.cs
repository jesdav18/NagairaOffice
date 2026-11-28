
namespace Nagaira.Office.Features.DependenciasTareas.Application.Dtos;

public sealed record DependenciaTareaDto(
    Guid OficinaId,
    Guid TareaId,
    Guid TareaPredecesoraId,
    string TipoDependencia,
    Guid SolicitudId);
