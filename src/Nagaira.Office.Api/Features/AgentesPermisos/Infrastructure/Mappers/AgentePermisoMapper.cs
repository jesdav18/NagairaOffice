using Nagaira.Office.Features.AgentesPermisos.Application.Dtos;
using Nagaira.Office.Features.AgentesPermisos.Application.Interfaces;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

namespace Nagaira.Office.Features.AgentesPermisos.Infrastructure.Mappers;

public sealed class AgentePermisoMapper : IAgentePermisoMapper
{
    public AgentePermisoDatos MapearDatos(GuardarAgentePermisoDto solicitud)
    {
        return new AgentePermisoDatos(
            solicitud.AgenteId,
            solicitud.PermisoId,
            solicitud.NivelAutorizacion);
    }

    public AgentePermisoDto MapearRespuesta(AgentePermiso entidad)
    {
        return new AgentePermisoDto(
            entidad.AgenteId,
            entidad.PermisoId,
            entidad.NivelAutorizacion,
            entidad.FechaRegistro);
    }
}
