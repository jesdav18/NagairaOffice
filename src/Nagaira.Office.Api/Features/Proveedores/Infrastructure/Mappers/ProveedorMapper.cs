using Nagaira.Office.Features.Proveedores.Application.Dtos;
using Nagaira.Office.Features.Proveedores.Application.Interfaces;
using Nagaira.Office.Features.Proveedores.Domain.Entities;

namespace Nagaira.Office.Features.Proveedores.Infrastructure.Mappers;

public sealed class ProveedorMapper : IProveedorMapper
{
    public ProveedorDatos MapearDatos(GuardarProveedorDto solicitud)
    {
        return new ProveedorDatos(
            solicitud.Nombre,
            solicitud.Codigo,
            solicitud.UrlBase);
    }

    public ProveedorDto MapearRespuesta(Proveedor entidad)
    {
        return new ProveedorDto(
            entidad.Id,
            entidad.Nombre,
            entidad.Codigo,
            entidad.UrlBase,
            entidad.Activo,
            entidad.FechaCreacion,
            entidad.FechaModificacion);
    }
}
