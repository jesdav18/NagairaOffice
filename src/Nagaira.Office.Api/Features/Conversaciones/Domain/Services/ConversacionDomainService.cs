using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Repositories;
using Nagaira.Office.Features.Conversaciones.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Conversaciones.Domain.Services;

public sealed class ConversacionDomainService(
    IConversacionRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<Conversacion, Guid, ConversacionDatos>(repository, timeProvider), IConversacionDomainService
{
    protected override Conversacion CrearEntidad(ConversacionDatos datos, DateTimeOffset fecha)
    {
        return Conversacion.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Conversacion entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        if (entidad.SolicitudId is not null)
        {
            await referencias.ExigirAsync<Solicitud>(registro => registro.Id == entidad.SolicitudId && registro.OficinaId == entidad.OficinaId, "SolicitudId", cancellationToken);
        }

    }
}
