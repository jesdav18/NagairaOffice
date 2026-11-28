using Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Interfaces;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;

namespace Nagaira.Office.Features.ProveedorCredenciales.Infrastructure.Mappers;

public sealed class ProveedorCredencialMapper : IProveedorCredencialMapper
{
    public ProveedorCredencialDatos MapearDatos(GuardarProveedorCredencialDto solicitud)
    {
        return new ProveedorCredencialDatos(
            solicitud.ProveedorId,
            solicitud.OficinaId,
            solicitud.Nombre,
            solicitud.SecretoReferencia);
    }

    public ProveedorCredencialDto MapearRespuesta(ProveedorCredencial entidad)
    {
        return new ProveedorCredencialDto(
            entidad.Id,
            entidad.ProveedorId,
            entidad.OficinaId,
            entidad.Nombre,
            entidad.SecretoReferencia,
            entidad.Activo,
            entidad.FechaRegistro,
            entidad.FechaModificacion);
    }
}
