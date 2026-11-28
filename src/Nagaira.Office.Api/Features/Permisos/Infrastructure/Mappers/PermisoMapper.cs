using Nagaira.Office.Features.Permisos.Application.Dtos;
using Nagaira.Office.Features.Permisos.Application.Interfaces;
using Nagaira.Office.Features.Permisos.Domain.Entities;

namespace Nagaira.Office.Features.Permisos.Infrastructure.Mappers;

public sealed class PermisoMapper : IPermisoMapper
{
    public PermisoDatos MapearDatos(GuardarPermisoDto solicitud)
    {
        return new PermisoDatos(
            solicitud.Codigo,
            solicitud.Nombre,
            solicitud.Descripcion);
    }

    public PermisoDto MapearRespuesta(Permiso entidad)
    {
        return new PermisoDto(
            entidad.Id,
            entidad.Codigo,
            entidad.Nombre,
            entidad.Descripcion,
            entidad.Activo);
    }
}
