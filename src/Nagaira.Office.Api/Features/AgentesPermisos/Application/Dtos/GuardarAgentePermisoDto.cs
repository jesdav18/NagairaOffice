
namespace Nagaira.Office.Features.AgentesPermisos.Application.Dtos;

public sealed record GuardarAgentePermisoDto(
    Guid AgenteId,
    Guid PermisoId,
    string NivelAutorizacion);
