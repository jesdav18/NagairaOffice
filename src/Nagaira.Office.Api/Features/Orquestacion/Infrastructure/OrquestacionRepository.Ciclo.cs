using Nagaira.Office.Features.Artefactos.Domain.Entities;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task<EstadoCicloOrquestacion> CargarCiclo(Conversacion conversacion, CancellationToken ct)
    {
        var ejecuciones = await db.Set<Ejecucion>().AsNoTracking()
            .Where(x => x.ConversacionId == conversacion.Id).ToArrayAsync(ct);
        var ids = ejecuciones.Select(x => x.Id).ToArray();
        var tareas = conversacion.SolicitudId.HasValue
            ? await db.Set<Tarea>().AsNoTracking()
                .Where(x => x.SolicitudId == conversacion.SolicitudId).ToArrayAsync(ct)
            : [];
        var aprobaciones = await db.Set<Aprobacion>().AsNoTracking()
            .Where(x => x.EjecucionId.HasValue && ids.Contains(x.EjecucionId.Value)).ToArrayAsync(ct);
        var dependencias = conversacion.SolicitudId.HasValue
            ? await db.Set<DependenciaTarea>().AsNoTracking()
                .Where(x => x.SolicitudId == conversacion.SolicitudId).ToArrayAsync(ct)
            : [];
        var artefactos = await db.Set<Artefacto>().AsNoTracking()
            .Where(x => x.EjecucionId.HasValue && ids.Contains(x.EjecucionId.Value))
            .ToArrayAsync(ct);
        var contratos = await db.Set<ContratoFinalizacion>().AsNoTracking()
            .Where(x => x.SolicitudId == conversacion.SolicitudId).ToArrayAsync(ct);
        return new(tareas, ejecuciones, aprobaciones, dependencias, artefactos, contratos);
    }

    private async Task RegistrarEsperaResultados(Conversacion conversacion, Ejecucion ejecucion,
        DecisionAgente? decision, Mensaje? respuesta, CancellationToken ct)
    {
        var detalle = decision?.Texto ?? "Esperando resultados del trabajo delegado o una decision de revision.";
        await Mensaje(conversacion, null, null, ejecucion.AgenteId, ejecucion.Id, ejecucion.TareaId,
            "ESPERA_RESULTADOS", detalle, "espera-resultados:" + ejecucion.Id, ct);
        if (respuesta is not null)
        {
            await Mensaje(conversacion, null, null, ejecucion.AgenteId, ejecucion.Id, ejecucion.TareaId,
                "ACCION_CONFIRMADA", JsonSerializer.Serialize(new
                {
                    decision = new { accion = "esperar", tareaId = decision?.TareaId },
                    resultado = "ESPERANDO_RESULTADOS",
                    respuestaId = respuesta.Id
                }, Json), "accion-confirmada:" + ejecucion.Id, ct);
        }

        await TerminarEjecucion(ejecucion, ct);
    }

    private async Task<bool> PrepararIntervencion(Conversacion conversacion, Ejecucion ejecucion,
        CancellationToken ct)
    {
        var estado = await CargarCiclo(conversacion, ct);
        var evaluacion = cicloOrquestacion.EvaluarIntervencion(estado, ejecucion);
        switch (evaluacion.Disposicion)
        {
            case DisposicionIntervencion.EsperarAprobacion:
                var pendiente = await db.Set<Ejecucion>().SingleAsync(x => x.Id == ejecucion.Id, ct);
                pendiente.ConservarEsperaAprobacion();
                await db.SaveChangesAsync(ct);
                return false;
            case DisposicionIntervencion.Descartar:
                await Evento(ejecucion, evaluacion.Codigo, evaluacion.Motivo, ct);
                await TerminarEjecucion(ejecucion, ct);
                return false;
            case DisposicionIntervencion.EsperarDependencias:
            case DisposicionIntervencion.EsperarTurno:
                return false;
            case DisposicionIntervencion.EsperarResultados:
                var tieneTrabajoIniciado = ejecucion.CheckpointReferencia is not null
                    || await db.Set<Nagaira.Office.Features.LlamadasModelo.Domain.Entities.LlamadaModelo>()
                        .AnyAsync(x => x.EjecucionId == ejecucion.Id, ct);
                if (!tieneTrabajoIniciado)
                {
                    await RegistrarEsperaResultados(conversacion, ejecucion, null, null, ct);
                    return false;
                }

                break;
        }

        return true;
    }

    private async Task MarcarTareaEnCurso(Ejecucion ejecucion, CancellationToken ct)
    {
        if (ejecucion.Tipo != "TAREA" || !ejecucion.TareaId.HasValue)
        {
            return;
        }

        var tarea = await db.Set<Tarea>().SingleAsync(x => x.Id == ejecucion.TareaId, ct);
        tarea.TransicionarOrquestacion("EN_CURSO", Ahora);
        await db.SaveChangesAsync(ct);
    }

    private async Task PropagarIncidencia(Conversacion conversacion, Ejecucion ejecucion,
        string motivo, CancellationToken ct)
    {
        if (conversacion.Estado is "CANCELADA" or "ACEPTADA")
        {
            return;
        }

        var actual = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x => x.Id == ejecucion.Id, ct);
        if (actual.Tipo == "TAREA" && actual.TareaId.HasValue)
        {
            var tarea = await db.Set<Tarea>().SingleAsync(x => x.Id == actual.TareaId, ct);
            if (tarea.Estado is "PENDIENTE" or "EN_CURSO" or "PAUSADA")
            {
                tarea.TransicionarOrquestacion(actual.Estado == "FALLIDA" ? "FALLIDA" : "BLOQUEADA", Ahora);
                await db.SaveChangesAsync(ct);
            }
        }

        await Mensaje(conversacion, null, null, null, ejecucion.Id, ejecucion.TareaId,
            "INCIDENCIA", motivo, "incidencia:" + ejecucion.Id, ct);
        if (conversacion.Estado == "ACTIVA" && actual.TareaId.HasValue)
        {
            await CoordinarTareaPadre(conversacion, actual.TareaId.Value,
                "subtarea-incidencia:" + actual.Id, ct);
        }

        if (conversacion.Estado == "ACTIVA")
        {
            await NotificarComunicacionFallida(conversacion, actual, motivo, ct);
        }

        var estado = await CargarCiclo(conversacion, ct);
        if (conversacion.Estado == "ACTIVA"
            && !cicloOrquestacion.HayResultadosPendientes(estado, ejecucion.Id))
        {
            await BloquearPorIncidencias(conversacion, motivo, ct);
        }
    }

    private async Task NotificarComunicacionFallida(Conversacion conversacion,
        Ejecucion ejecucion, string motivo, CancellationToken ct)
    {
        if (ejecucion.Tipo != "MENSAJE"
            || ejecucion.ClaveOperacion?.StartsWith("mensaje:", StringComparison.Ordinal) != true
            || !Guid.TryParse(ejecucion.ClaveOperacion[8..], out var origenId))
        {
            return;
        }

        var origen = await db.Set<Ejecucion>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == origenId && x.ConversacionId == conversacion.Id, ct);
        if (origen is null || origen.Tipo == "MENSAJE")
        {
            return;
        }

        await Mensaje(conversacion, null, null, origen.AgenteId, ejecucion.Id, origen.TareaId,
            "COMUNICACION_FALLIDA", motivo, "comunicacion-fallida:" + ejecucion.Id, ct);
        await Programar(conversacion, origen.AgenteId, origen.TareaId, origen.Tipo!,
            "comunicacion:" + ejecucion.Id, ct);
    }

    private async Task CerrarDecisionBloqueada(Conversacion conversacion, Ejecucion ejecucion,
        Mensaje respuesta, string motivo, CancellationToken ct)
    {
        var actual = await db.Set<Ejecucion>().SingleAsync(x => x.Id == ejecucion.Id, ct);
        actual.CerrarIntervencion("BLOQUEADA", Ahora);
        await db.SaveChangesAsync(ct);
        await Mensaje(conversacion, null, null, ejecucion.AgenteId, ejecucion.Id, ejecucion.TareaId,
            "ACCION_CONFIRMADA", JsonSerializer.Serialize(new
            {
                decision = new { accion = "bloquear" },
                resultado = "INTERVENCION_BLOQUEADA",
                respuestaId = respuesta.Id
            }, Json), "accion-confirmada:" + ejecucion.Id, ct);
        await Evento(ejecucion, "FIN", motivo, ct);
        await PropagarIncidencia(conversacion, ejecucion, motivo, ct);
    }

    private async Task CoordinarTrasRevision(Conversacion conversacion, Aprobacion aprobacion,
        CancellationToken ct)
    {
        var solicitud = await db.Set<Solicitud>().AsNoTracking()
            .SingleAsync(x => x.Id == conversacion.SolicitudId, ct);
        if (aprobacion.TareaId.HasValue)
        {
            await CoordinarTareaPadre(conversacion, aprobacion.TareaId.Value,
                "subtarea-revisada:" + aprobacion.Id, ct);
        }

        var estado = await CargarCiclo(conversacion, ct);
        if (!cicloOrquestacion.HayResultadosPendientes(estado, Guid.Empty)
            && cicloOrquestacion.TieneImpedimentoConfirmado(estado))
        {
            await BloquearPorIncidencias(conversacion,
                "El trabajo pendiente tiene un impedimento confirmado.", ct);
            return;
        }

        if (estado.Tareas.Any(x => x.Estado == "REQUIERE_CAMBIOS"
                && (x.TareaPadreId is null || estado.Tareas.Any(p => p.Id == x.TareaPadreId
                    && p.Estado is "BLOQUEADA" or "FALLIDA" or "CANCELADA")))
            || !cicloOrquestacion.HayResultadosPendientes(estado, Guid.Empty))
        {
            await Programar(conversacion, solicitud.AgenteOrquestadorId!.Value, null,
                "COORDINACION", "aprobacion:" + aprobacion.Id, ct);
        }
    }

    private async Task BloquearPorIncidencias(Conversacion conversacion, string motivo, CancellationToken ct)
    {
        var causas = await db.Set<Mensaje>().AsNoTracking()
            .Where(x => x.ConversacionId == conversacion.Id && x.Tipo == "INCIDENCIA")
            .OrderBy(x => x.Secuencia).Select(x => x.Contenido).ToArrayAsync(ct);
        var detalle = string.Join(Environment.NewLine, causas.Append(motivo).Distinct(StringComparer.Ordinal));
        await BloquearConversacion(conversacion, detalle, ct);
    }

    private async Task CompletarFechaCierre(Guid ejecucionId, CancellationToken ct)
    {
        var ejecucion = await db.Set<Ejecucion>().SingleAsync(x => x.Id == ejecucionId, ct);
        await db.Entry(ejecucion).ReloadAsync(ct);
        ejecucion.CompletarFechaCierre(Ahora);
        await db.SaveChangesAsync(ct);
    }

    private async Task SincronizarControl(Conversacion conversacion, string accion, CancellationToken ct)
    {
        var tareas = await db.Set<Tarea>()
            .Where(x => x.SolicitudId == conversacion.SolicitudId).ToArrayAsync(ct);
        foreach (var tarea in tareas)
        {
            if (accion == "pausar" && tarea.Estado is "PENDIENTE" or "EN_CURSO")
            {
                tarea.TransicionarOrquestacion("PAUSADA", Ahora);
            }
            else if (accion == "reanudar" && tarea.Estado == "PAUSADA")
            {
                tarea.TransicionarOrquestacion("PENDIENTE", Ahora);
            }
        }

        var ejecuciones = await db.Set<Ejecucion>()
            .Where(x => x.ConversacionId == conversacion.Id).ToArrayAsync(ct);
        foreach (var ejecucion in ejecuciones)
        {
            await db.Entry(ejecucion).ReloadAsync(ct);
            ejecucion.CompletarFechaCierre(Ahora);
        }

        if (accion == "reanudar" && conversacion.SolicitudId.HasValue
            && await db.Set<Aprobacion>().AnyAsync(x => x.SolicitudId == conversacion.SolicitudId
                && x.Accion == "ACEPTAR_SOLICITUD" && x.Estado == "PENDIENTE", ct))
        {
            var solicitud = await db.Set<Solicitud>()
                .SingleAsync(x => x.Id == conversacion.SolicitudId, ct);
            await db.Entry(solicitud).ReloadAsync(ct);
            solicitud.RestaurarRevision(Ahora);
        }

        await db.SaveChangesAsync(ct);
        if (accion == "reanudar")
        {
            var estado = await CargarCiclo(conversacion, ct);
            if (!cicloOrquestacion.HayResultadosPendientes(estado, Guid.Empty)
                && cicloOrquestacion.TieneImpedimentoConfirmado(estado))
            {
                await BloquearPorIncidencias(conversacion,
                    "La reanudacion conserva el impedimento confirmado del trabajo pendiente.", ct);
            }
        }
    }
    private async Task CambiarTarea(Guid id, string estado, CancellationToken ct)
    {
        var tarea = await db.Set<Tarea>().SingleAsync(x => x.Id == id, ct);
        await db.Entry(tarea).ReloadAsync(ct);
        tarea.TransicionarOrquestacion(estado, Ahora);
        await db.SaveChangesAsync(ct);
    }

    private async Task CambiarSolicitud(Guid id, string estado, CancellationToken ct)
    {
        var solicitud = await db.Set<Solicitud>().SingleAsync(x => x.Id == id, ct);
        await db.Entry(solicitud).ReloadAsync(ct);
        solicitud.TransicionarOrquestacion(estado, Ahora);
        await db.SaveChangesAsync(ct);
    }

    private async Task CambiarConversacion(Guid id, string estado, CancellationToken ct)
    {
        var conversacion = await db.Set<Conversacion>().SingleAsync(x => x.Id == id, ct);
        await db.Entry(conversacion).ReloadAsync(ct);
        conversacion.TransicionarOrquestacion(estado, Ahora);
        await db.SaveChangesAsync(ct);
    }

    private async Task RegistrarCambioSolicitud(Guid id, CancellationToken ct)
    {
        var solicitud = await db.Set<Solicitud>().SingleAsync(x => x.Id == id, ct);
        await db.Entry(solicitud).ReloadAsync(ct);
        solicitud.RegistrarCambioOrquestacion(Ahora);
        await db.SaveChangesAsync(ct);
    }

}
