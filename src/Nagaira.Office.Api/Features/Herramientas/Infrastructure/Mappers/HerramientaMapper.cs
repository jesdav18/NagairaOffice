using Nagaira.Office.Features.Herramientas.Application.Dtos;
using Nagaira.Office.Features.Herramientas.Application.Interfaces;
using Nagaira.Office.Features.Herramientas.Domain.Entities;

namespace Nagaira.Office.Features.Herramientas.Infrastructure.Mappers;

public sealed class HerramientaMapper : IHerramientaMapper
{
    public HerramientaDatos MapearDatos(GuardarHerramientaDto solicitud)
    {
        return new HerramientaDatos(
            solicitud.OficinaId,
            solicitud.Nombre,
            solicitud.Descripcion,
            solicitud.Codigo,
            solicitud.Tipo,
            solicitud.Configuracion);
    }

    public HerramientaDto MapearRespuesta(Herramienta entidad)
    {
        return new HerramientaDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.Nombre,
            entidad.Descripcion,
            entidad.Codigo,
            entidad.Tipo,
            entidad.Configuracion,
            entidad.Activo,
            entidad.FechaCreacion,
            entidad.FechaModificacion);
    }
}
