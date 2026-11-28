using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Repositories;
using Nagaira.Office.Features.Artefactos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Artefactos.Domain.Services;

public sealed class ArtefactoDomainService(
    IArtefactoRepository repository,
    IntegridadReferencias referencias,
    IntegridadCoherencia coherencia,
    TimeProvider timeProvider)
    : RegistroDomainService<Artefacto, Guid, ArtefactoDatos>(repository, timeProvider), IArtefactoDomainService
{
    protected override Artefacto CrearEntidad(ArtefactoDatos datos, DateTimeOffset fecha)
    {
        return Artefacto.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(Artefacto entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        if (entidad.SolicitudId is not null)
        {
            await referencias.ExigirAsync<Solicitud>(registro => registro.Id == entidad.SolicitudId && registro.OficinaId == entidad.OficinaId, "SolicitudId", cancellationToken);
        }

        if (entidad.TareaId is not null)
        {
            await referencias.ExigirAsync<Tarea>(registro => registro.Id == entidad.TareaId && registro.OficinaId == entidad.OficinaId && (entidad.SolicitudId == null || registro.SolicitudId == entidad.SolicitudId), "TareaId", cancellationToken);
        }

        if (entidad.EjecucionId is not null)
        {
            await referencias.ExigirAsync<Ejecucion>(registro => registro.Id == entidad.EjecucionId && registro.OficinaId == entidad.OficinaId && (entidad.TareaId == null || registro.TareaId == entidad.TareaId), "EjecucionId", cancellationToken);
        }

        await coherencia.ValidarArtefactoAsync(entidad, cancellationToken);
    }
}
