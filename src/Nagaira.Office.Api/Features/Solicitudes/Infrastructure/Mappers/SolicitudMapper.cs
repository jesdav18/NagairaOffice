using Nagaira.Office.Features.Solicitudes.Application.Dtos;
using Nagaira.Office.Features.Solicitudes.Application.Interfaces;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Solicitudes.Infrastructure.Mappers;

public sealed class SolicitudMapper : ISolicitudMapper
{
    public SolicitudDatos MapearDatos(GuardarSolicitudDto solicitud)
    {
        return new SolicitudDatos(
            solicitud.OficinaId,
            solicitud.AgenteOrquestadorId,
            solicitud.Titulo,
            solicitud.Descripcion,
            solicitud.Estado);
    }

    public SolicitudDto MapearRespuesta(Solicitud entidad)
    {
        return new SolicitudDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.AgenteOrquestadorId,
            entidad.Titulo,
            entidad.Descripcion,
            entidad.Activo,
            entidad.Estado,
            entidad.FechaRegistro,
            entidad.FechaModificacion);
    }
}
