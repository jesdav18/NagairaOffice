using Nagaira.Office.Features.Mensajes.Application.Dtos;
using Nagaira.Office.Features.Mensajes.Application.Interfaces;
using Nagaira.Office.Features.Mensajes.Domain.Entities;

namespace Nagaira.Office.Features.Mensajes.Infrastructure.Mappers;

public sealed class MensajeMapper : IMensajeMapper
{
    public MensajeDatos MapearDatos(GuardarMensajeDto solicitud)
    {
        return new MensajeDatos(
            solicitud.ConversacionId,
            solicitud.AgenteEmisorId,
            solicitud.Contenido);
    }

    public MensajeDto MapearRespuesta(Mensaje entidad)
    {
        return new MensajeDto(
            entidad.Id,
            entidad.ConversacionId,
            entidad.AgenteEmisorId,
            entidad.Contenido,
            entidad.FechaEnvio,
            entidad.Activo);
    }
}
