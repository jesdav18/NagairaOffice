
namespace Nagaira.Office.Features.AgentesPermisos.Application.Dtos;

public sealed record AgentePermisoDto(
    Guid AgenteId,
    Guid PermisoId,
    string NivelAutorizacion,
    DateTimeOffset FechaRegistro);
