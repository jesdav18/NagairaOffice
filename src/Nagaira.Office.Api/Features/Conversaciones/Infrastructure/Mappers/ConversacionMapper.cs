using Nagaira.Office.Features.Conversaciones.Application.Dtos;
using Nagaira.Office.Features.Conversaciones.Application.Interfaces;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;

namespace Nagaira.Office.Features.Conversaciones.Infrastructure.Mappers;

public sealed class ConversacionMapper : IConversacionMapper
{
    public ConversacionDatos MapearDatos(GuardarConversacionDto solicitud)
    {
        return new ConversacionDatos(
            solicitud.OficinaId,
            solicitud.SolicitudId,
            solicitud.Estado);
    }

    public ConversacionDto MapearRespuesta(Conversacion entidad)
    {
        return new ConversacionDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.SolicitudId,
            entidad.FechaCreacion,
            entidad.FechaModificacion,
            entidad.Estado,
            entidad.Activo);
    }
}
