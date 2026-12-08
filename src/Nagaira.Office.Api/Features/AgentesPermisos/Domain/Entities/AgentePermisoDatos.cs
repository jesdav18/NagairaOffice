
namespace Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

public sealed record AgentePermisoDatos(
    Guid AgenteId,
    Guid PermisoId,
    string NivelAutorizacion,
    Guid OficinaId = default);
