using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Repositories;
using Nagaira.Office.Features.DependenciasTareas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.DependenciasTareas.Domain.Services;

public sealed class DependenciaTareaDomainService(
    IDependenciaTareaRepository repository,
    IntegridadReferencias referencias,
    IntegridadGrafoTareas grafos,
    TimeProvider timeProvider)
    : RegistroDomainService<DependenciaTarea, DependenciaTareaClave, DependenciaTareaDatos>(repository, timeProvider), IDependenciaTareaDomainService
{
    protected override DependenciaTarea CrearEntidad(DependenciaTareaDatos datos, DateTimeOffset fecha)
    {
        return DependenciaTarea.Crear(datos, fecha);
    }

    protected override async Task ValidarRelacionesAsync(DependenciaTarea entidad, CancellationToken cancellationToken)
    {
        await referencias.ExigirAsync<Oficina>(registro => registro.Id == entidad.OficinaId, "OficinaId", cancellationToken);
        await referencias.ExigirAsync<Tarea>(registro => registro.Id == entidad.TareaId && registro.OficinaId == entidad.OficinaId && registro.SolicitudId == entidad.SolicitudId, "TareaId", cancellationToken);
        await referencias.ExigirAsync<Tarea>(registro => registro.Id == entidad.TareaPredecesoraId && registro.OficinaId == entidad.OficinaId && registro.SolicitudId == entidad.SolicitudId, "TareaPredecesoraId", cancellationToken);
        await referencias.ExigirAsync<Solicitud>(registro => registro.Id == entidad.SolicitudId && registro.OficinaId == entidad.OficinaId, "SolicitudId", cancellationToken);
        await grafos.ValidarDependenciaAsync(entidad, cancellationToken);
    }
}
