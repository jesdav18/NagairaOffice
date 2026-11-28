using Nagaira.Office.Features.Aprobaciones.Application.Dtos;
using Nagaira.Office.Features.Aprobaciones.Application.Interfaces;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;

namespace Nagaira.Office.Features.Aprobaciones.Infrastructure.Mappers;

public sealed class AprobacionMapper : IAprobacionMapper
{
    public AprobacionDatos MapearDatos(GuardarAprobacionDto solicitud)
    {
        return new AprobacionDatos(
            solicitud.OficinaId,
            solicitud.TareaId,
            solicitud.EjecucionId,
            solicitud.AgenteSolicitanteId,
            solicitud.AgenteAprobadorId,
            solicitud.Accion,
            solicitud.Motivo,
            solicitud.Estado,
            solicitud.FechaDecision);
    }

    public AprobacionDto MapearRespuesta(Aprobacion entidad)
    {
        return new AprobacionDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.TareaId,
            entidad.EjecucionId,
            entidad.AgenteSolicitanteId,
            entidad.AgenteAprobadorId,
            entidad.Accion,
            entidad.Motivo,
            entidad.Estado,
            entidad.FechaSolicitud,
            entidad.FechaDecision);
    }
}
