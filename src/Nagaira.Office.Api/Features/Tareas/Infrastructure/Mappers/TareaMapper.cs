using Nagaira.Office.Features.Tareas.Application.Dtos;
using Nagaira.Office.Features.Tareas.Application.Interfaces;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Tareas.Infrastructure.Mappers;

public sealed class TareaMapper : ITareaMapper
{
    public TareaDatos MapearDatos(GuardarTareaDto solicitud)
    {
        return new TareaDatos(
            solicitud.OficinaId,
            solicitud.SolicitudId,
            solicitud.TareaPadreId,
            solicitud.AgenteId,
            solicitud.Nombre,
            solicitud.Descripcion,
            solicitud.Prioridad,
            solicitud.Estado,
            solicitud.FechaFinalizacion);
    }

    public TareaDto MapearRespuesta(Tarea entidad)
    {
        return new TareaDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.SolicitudId,
            entidad.TareaPadreId,
            entidad.AgenteId,
            entidad.Nombre,
            entidad.Descripcion,
            entidad.Prioridad,
            entidad.Estado,
            entidad.Activo,
            entidad.FechaRegistro,
            entidad.FechaModificacion,
            entidad.FechaFinalizacion);
    }
}
