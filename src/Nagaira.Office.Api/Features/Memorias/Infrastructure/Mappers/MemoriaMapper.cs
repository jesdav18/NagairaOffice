using Nagaira.Office.Features.Memorias.Application.Dtos;
using Nagaira.Office.Features.Memorias.Application.Interfaces;
using Nagaira.Office.Features.Memorias.Domain.Entities;

namespace Nagaira.Office.Features.Memorias.Infrastructure.Mappers;

public sealed class MemoriaMapper : IMemoriaMapper
{
    public MemoriaDatos MapearDatos(GuardarMemoriaDto solicitud)
    {
        return new MemoriaDatos(
            solicitud.OficinaId,
            solicitud.AgenteId,
            solicitud.SolicitudId,
            solicitud.Contenido,
            solicitud.Tipo);
    }

    public MemoriaDto MapearRespuesta(Memoria entidad)
    {
        return new MemoriaDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.AgenteId,
            entidad.SolicitudId,
            entidad.Contenido,
            entidad.Tipo,
            entidad.Activo,
            entidad.FechaRegistro,
            entidad.FechaModificacion);
    }
}
