using Nagaira.Office.Features.AgentesModelos.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;

namespace Nagaira.Office.Features.Shared.Domain;

public sealed class IntegridadCoherencia(IIntegridadRepository repository, IntegridadReferencias referencias)
{
    public async Task ValidarReferenciasEjecucionAsync(Ejecucion ejecucion, CancellationToken cancellationToken)
    {
        var aprobacionIncompatible = await repository.ExisteAsync<Aprobacion>(
            registro => registro.EjecucionId == ejecucion.Id && registro.TareaId != null
                && registro.TareaId != ejecucion.TareaId, cancellationToken);
        var artefactoIncompatible = await repository.ExisteAsync<Artefacto>(
            registro => registro.EjecucionId == ejecucion.Id && registro.TareaId != null
                && registro.TareaId != ejecucion.TareaId, cancellationToken, incluirInactivos: true);
        ReglasRegistro.Requerir(!aprobacionIncompatible && !artefactoIncompatible,
            "La tarea de la ejecución está referenciada por una aprobación o un artefacto.");
        await ValidarSolicitudesDeArtefactosAsync(ejecucion, cancellationToken);
    }

    private async Task ValidarSolicitudesDeArtefactosAsync(Ejecucion ejecucion, CancellationToken cancellationToken)
    {
        var artefactos = await repository.ListarAsync<Artefacto>(
            registro => registro.EjecucionId == ejecucion.Id && registro.SolicitudId != null,
            cancellationToken, incluirInactivos: true);

        if (artefactos.Count == 0)
        {
            return;
        }

        if (ejecucion.SolicitudId.HasValue)
        {
            ReglasRegistro.Requerir(artefactos.All(a => a.SolicitudId == ejecucion.SolicitudId), "Artefacto de otra solicitud.");
            return;
        }
        var tareas = await repository.ListarAsync<Tarea>(registro => registro.Id == ejecucion.TareaId,
            cancellationToken, incluirInactivos: true);
        var tarea = tareas.SingleOrDefault();
        ReglasRegistro.Requerir(tarea is not null && artefactos.All(artefacto => artefacto.SolicitudId == tarea.SolicitudId),
            "La solicitud de la ejecución está referenciada por un artefacto incompatible.");
    }

    public async Task ValidarArtefactoAsync(Artefacto artefacto, CancellationToken cancellationToken)
    {
        if (artefacto.EjecucionId is null || artefacto.SolicitudId is null)
        {
            return;
        }

        var ejecucion = await repository.ObtenerAsync<Ejecucion>(registro => registro.Id == artefacto.EjecucionId, cancellationToken);
        if (ejecucion?.SolicitudId is not null)
        {
            ReglasRegistro.Requerir(ejecucion.SolicitudId == artefacto.SolicitudId && ejecucion.OficinaId == artefacto.OficinaId && (artefacto.TareaId is null || ejecucion.TareaId == artefacto.TareaId), "Artefacto incompatible con su ejecucion.");
            return;
        }
        ReglasRegistro.Requerir(ejecucion?.TareaId is not null,
            "La ejecución del artefacto debe tener una tarea de la solicitud indicada.");
        await referencias.ExigirAsync<Tarea>(registro => registro.Id == ejecucion!.TareaId
            && registro.SolicitudId == artefacto.SolicitudId && registro.OficinaId == artefacto.OficinaId,
            "SolicitudId de la ejecución", cancellationToken);
    }

    public async Task ValidarLlamadaAsync(LlamadaModelo llamada, CancellationToken cancellationToken)
    {
        var ejecucion = await repository.ObtenerAsync<Ejecucion>(registro => registro.Id == llamada.EjecucionId, cancellationToken);
        ReglasRegistro.Requerir(ejecucion is not null, "La ejecución no existe o está inactiva.");
        await referencias.ExigirAsync<AgenteModelo>(registro => registro.AgenteId == ejecucion!.AgenteId
            && registro.ModeloId == llamada.ModeloId, "ModeloId asignado al agente de la ejecución", cancellationToken);
    }
}
