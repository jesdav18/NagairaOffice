using Nagaira.Office.Features.ConversacionesParticipantes.Application.Dtos;
using Nagaira.Office.Features.ConversacionesParticipantes.Application.Interfaces;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Infrastructure.Mappers;

public sealed class ConversacionParticipanteMapper : IConversacionParticipanteMapper
{
    public ConversacionParticipanteDatos MapearDatos(GuardarConversacionParticipanteDto solicitud)
    {
        return new ConversacionParticipanteDatos(
            solicitud.OficinaId,
            solicitud.ConversacionId,
            solicitud.AgenteId);
    }

    public ConversacionParticipanteDto MapearRespuesta(ConversacionParticipante entidad)
    {
        return new ConversacionParticipanteDto(
            entidad.OficinaId,
            entidad.ConversacionId,
            entidad.AgenteId,
            entidad.FechaIngreso,
            entidad.Activo);
    }
}
