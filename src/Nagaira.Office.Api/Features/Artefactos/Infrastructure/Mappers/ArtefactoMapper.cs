using Nagaira.Office.Features.Artefactos.Application.Dtos;
using Nagaira.Office.Features.Artefactos.Application.Interfaces;
using Nagaira.Office.Features.Artefactos.Domain.Entities;

namespace Nagaira.Office.Features.Artefactos.Infrastructure.Mappers;

public sealed class ArtefactoMapper : IArtefactoMapper
{
    public ArtefactoDatos MapearDatos(GuardarArtefactoDto solicitud)
    {
        return new ArtefactoDatos(
            solicitud.OficinaId,
            solicitud.SolicitudId,
            solicitud.TareaId,
            solicitud.EjecucionId,
            solicitud.Nombre,
            solicitud.Tipo,
            solicitud.Ubicacion);
    }

    public ArtefactoDto MapearRespuesta(Artefacto entidad)
    {
        return new ArtefactoDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.SolicitudId,
            entidad.TareaId,
            entidad.EjecucionId,
            entidad.Nombre,
            entidad.Tipo,
            entidad.Ubicacion,
            entidad.FechaCreacion,
            entidad.Activo);
    }
}
