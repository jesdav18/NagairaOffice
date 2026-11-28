using Nagaira.Office.Features.OficinasApariencias.Application.Dtos;
using Nagaira.Office.Features.OficinasApariencias.Application.Interfaces;
using Nagaira.Office.Features.OficinasApariencias.Domain.Entities;

namespace Nagaira.Office.Features.OficinasApariencias.Infrastructure.Mappers;

public sealed class OficinaAparienciaMapper : IOficinaAparienciaMapper
{
    public OficinaAparienciaDatos MapearDatos(GuardarOficinaAparienciaDto solicitud)
    {
        return new OficinaAparienciaDatos(
            solicitud.OficinaId,
            solicitud.Nombre,
            solicitud.Configuracion);
    }

    public OficinaAparienciaDto MapearRespuesta(OficinaApariencia entidad)
    {
        return new OficinaAparienciaDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.Nombre,
            entidad.Configuracion,
            entidad.Activo,
            entidad.FechaCreacion,
            entidad.FechaModificacion);
    }
}
