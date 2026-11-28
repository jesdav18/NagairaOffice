
namespace Nagaira.Office.Features.DependenciasTareas.Domain.Entities;

public sealed record DependenciaTareaDatos(
    Guid OficinaId,
    Guid TareaId,
    Guid TareaPredecesoraId,
    string TipoDependencia,
    Guid SolicitudId);
