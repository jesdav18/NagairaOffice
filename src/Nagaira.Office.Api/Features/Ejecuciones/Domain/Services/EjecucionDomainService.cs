using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Repositories;
using Nagaira.Office.Features.Ejecuciones.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Ejecuciones.Domain.Services;

public sealed class EjecucionDomainService(
    IEjecucionRepository repository,
    IntegridadReferencias referencias,
    IntegridadCoherencia coherencia,
    TimeProvider timeProvider)
    : RegistroDomainService<Ejecucion, Guid, EjecucionDatos>(repository, timeProvider), IEjecucionDomainService
{
    protected override Ejecucion CrearEntidad(EjecucionDatos datos, DateTimeOffset fecha)
    {
        return Ejecucion.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Ejecucion entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        await referencias.ExigirAsync<Agente>(registro => registro.Id == entidad.AgenteId && registro.OficinaId == entidad.OficinaId, "AgenteId", cancellationToken);
        if (entidad.TareaId is not null)
        {
            await referencias.ExigirAsync<Tarea>(registro => registro.Id == entidad.TareaId && registro.OficinaId == entidad.OficinaId, "TareaId", cancellationToken);
        }
        await coherencia.ValidarReferenciasEjecucionAsync(entidad, cancellationToken);
    }
}
