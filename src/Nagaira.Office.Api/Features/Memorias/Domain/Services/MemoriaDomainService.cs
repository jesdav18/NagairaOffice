using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Memorias.Domain.Entities;
using Nagaira.Office.Features.Memorias.Domain.Repositories;
using Nagaira.Office.Features.Memorias.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Memorias.Domain.Services;

public sealed class MemoriaDomainService(
    IMemoriaRepository repository,
    IntegridadReferencias referencias,
    TimeProvider timeProvider)
    : RegistroDomainService<Memoria, Guid, MemoriaDatos>(repository, timeProvider), IMemoriaDomainService
{
    protected override Memoria CrearEntidad(MemoriaDatos datos, DateTimeOffset fecha)
    {
        return Memoria.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Memoria entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        if (entidad.AgenteId is not null)
        {
            await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteId && registro.OficinaId == entidad.OficinaId, "AgenteId", cancellationToken);
        }

        if (entidad.SolicitudId is not null)
        {
            await referencias.ExigirAsync<Solicitud>(registro => registro.Id == entidad.SolicitudId && registro.OficinaId == entidad.OficinaId, "SolicitudId", cancellationToken);
        }

    }
}
