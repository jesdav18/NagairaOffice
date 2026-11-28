using Nagaira.Office.Features.DependenciasTareas.Application.Dtos;
using Nagaira.Office.Features.DependenciasTareas.Application.Interfaces;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;

namespace Nagaira.Office.Features.DependenciasTareas.Infrastructure.Mappers;

public sealed class DependenciaTareaMapper : IDependenciaTareaMapper
{
    public DependenciaTareaDatos MapearDatos(GuardarDependenciaTareaDto solicitud)
    {
        return new DependenciaTareaDatos(
            solicitud.OficinaId,
            solicitud.TareaId,
            solicitud.TareaPredecesoraId,
            solicitud.TipoDependencia,
            solicitud.SolicitudId);
    }

    public DependenciaTareaDto MapearRespuesta(DependenciaTarea entidad)
    {
        return new DependenciaTareaDto(
            entidad.OficinaId,
            entidad.TareaId,
            entidad.TareaPredecesoraId,
            entidad.TipoDependencia,
            entidad.SolicitudId);
    }
}
