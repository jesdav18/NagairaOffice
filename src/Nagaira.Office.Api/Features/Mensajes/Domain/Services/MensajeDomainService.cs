using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Repositories;
using Nagaira.Office.Features.Mensajes.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Mensajes.Domain.Services;

public sealed class MensajeDomainService(
    IMensajeRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<Mensaje, Guid, MensajeDatos>(repository, timeProvider), IMensajeDomainService
{
    protected override Mensaje CrearEntidad(MensajeDatos datos, DateTimeOffset fecha)
    {
        return Mensaje.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Mensaje entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Conversacion>(registro => registro.Id == entidad.ConversacionId, "ConversacionId", cancellationToken);
        if (entidad.AgenteEmisorId is null) return;
        await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteEmisorId, "AgenteEmisorId", cancellationToken);
        await referencias.ExigirAsync<ConversacionParticipante>(registro => registro.ConversacionId == entidad.ConversacionId && registro.AgenteId == entidad.AgenteEmisorId, "AgenteEmisorId debe participar en la conversación", cancellationToken);
    }
}
