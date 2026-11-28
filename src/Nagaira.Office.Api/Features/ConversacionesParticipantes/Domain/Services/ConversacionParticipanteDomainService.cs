using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Repositories;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Domain.Services;

public sealed class ConversacionParticipanteDomainService(
    IConversacionParticipanteRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<ConversacionParticipante, ConversacionParticipanteClave, ConversacionParticipanteDatos>(repository, timeProvider), IConversacionParticipanteDomainService
{
    protected override ConversacionParticipante CrearEntidad(ConversacionParticipanteDatos datos, DateTimeOffset fecha)
    {
        return ConversacionParticipante.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(ConversacionParticipante entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        await referencias.ExigirAsync<Conversacion>(registro => registro.Id == entidad.ConversacionId && registro.OficinaId == entidad.OficinaId, "ConversacionId", cancellationToken);
        await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteId && registro.OficinaId == entidad.OficinaId, "AgenteId", cancellationToken);
    }
}
