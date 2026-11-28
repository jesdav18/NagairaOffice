using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Repositories;
using Nagaira.Office.Features.Solicitudes.Domain.Services.Interfaces;

namespace Nagaira.Office.Features.Solicitudes.Domain.Services;

public sealed class SolicitudDomainService(
    ISolicitudRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<Solicitud, Guid, SolicitudDatos>(repository, timeProvider), ISolicitudDomainService
{
    protected override Solicitud CrearEntidad(SolicitudDatos datos, DateTimeOffset fecha)
    {
        return Solicitud.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Solicitud entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        if (entidad.AgenteOrquestadorId is not null)
        {
            await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteOrquestadorId && registro.OficinaId == entidad.OficinaId, "AgenteOrquestadorId", cancellationToken);
        }

    }
}
