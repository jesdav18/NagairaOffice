using Nagaira.Office.Features.Ejecuciones.Application.Dtos;
using Nagaira.Office.Features.Ejecuciones.Application.Interfaces;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;

namespace Nagaira.Office.Features.Ejecuciones.Infrastructure.Mappers;

public sealed class EjecucionMapper : IEjecucionMapper
{
    public EjecucionDatos MapearDatos(GuardarEjecucionDto solicitud)
    {
        return new EjecucionDatos(
            solicitud.OficinaId,
            solicitud.AgenteId,
            solicitud.TareaId,
            solicitud.Estado,
            solicitud.CheckpointReferencia,
            solicitud.FechaHoraReanudacion,
            solicitud.FechaHoraFin);
    }

    public EjecucionDto MapearRespuesta(Ejecucion entidad)
    {
        return new EjecucionDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.AgenteId,
            entidad.TareaId,
            entidad.Estado,
            entidad.Activo,
            entidad.FechaHoraInicio,
            entidad.CheckpointReferencia,
            entidad.FechaHoraReanudacion,
            entidad.FechaHoraFin);
    }
}
