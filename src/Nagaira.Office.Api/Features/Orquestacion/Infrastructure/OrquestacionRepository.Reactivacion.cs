using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task ReactivarPorUsuario(Conversacion conversacion, Guid usuario, CancellationToken ct)
    {
        var ejecuciones = await db.Set<Ejecucion>().Where(x => x.ConversacionId == conversacion.Id)
            .ToArrayAsync(ct);
        var ids = ejecuciones.Select(x => x.Id).ToArray();
        var herramientas = await db.Set<InvocacionHerramienta>().AsNoTracking()
            .Where(x => ids.Contains(x.EjecucionId)).ToArrayAsync(ct);
        var llamadas = await db.Set<LlamadaModelo>().AsNoTracking()
            .Where(x => ids.Contains(x.EjecucionId)).ToArrayAsync(ct);
        recuperacionOperativa.ValidarReactivacion(conversacion, ejecuciones, herramientas, llamadas);
        conversacion.RestaurarTrasResultadoConfirmado(Ahora);
        var tareas = await db.Set<Tarea>().Where(x => x.SolicitudId == conversacion.SolicitudId)
            .ToArrayAsync(ct);
        var recuperadas = tareas.Where(x => x.Estado is "BLOQUEADA" or "FALLIDA").ToArray();
        foreach (var tarea in recuperadas)
        {
            tarea.ReactivarPorUsuario(Ahora);
        }

        Solicitud? solicitud = null;
        if (conversacion.SolicitudId.HasValue)
        {
            solicitud = await db.Set<Solicitud>().SingleAsync(x => x.Id == conversacion.SolicitudId, ct);
            solicitud.RestaurarTrasResultadoConfirmado(Ahora);
        }

        await db.SaveChangesAsync(ct);
        var mensaje = await Mensaje(conversacion, null, usuario, null, null, null,
            "REACTIVACION_USUARIO", "El usuario solicita continuar despues de atender el bloqueo. "
                + "Se conservan el historial, los consumos y los limites originales.",
            "reactivacion:" + conversacion.Version, ct);
        foreach (var tarea in recuperadas)
        {
            await Programar(conversacion, tarea.AgenteId!.Value, tarea.Id, "TAREA",
                "reactivacion:" + mensaje.Id + ":" + tarea.Id, ct);
        }

        var aprobaciones = await db.Set<Aprobacion>().Where(x => x.Estado == "PENDIENTE"
            && x.EjecucionId.HasValue && ids.Contains(x.EjecucionId.Value)).ToArrayAsync(ct);
        foreach (var aprobacion in aprobaciones.Where(x => x.AgenteAprobadorId.HasValue))
        {
            var revisiones = ejecuciones.Where(x =>
                Nagaira.Office.Features.Orquestacion.Domain.ReferenciaRevision.Leer(x.ClaveOperacion)
                    == aprobacion.Id).ToArray();
            if (!revisiones.Any(x => x.Estado is "PENDIENTE" or "EN_CURSO" or "ESPERANDO_APROBACION"))
            {
                await Programar(conversacion, aprobacion.AgenteAprobadorId!.Value,
                    null, "REVISION", "revisar:" + aprobacion.Id + ":reactivacion:" + mensaje.Id, ct);
            }
        }

        await db.SaveChangesAsync(ct);
        if (solicitud is not null)
        {
            if (aprobaciones.Any(x => x.Accion == "ACEPTAR_SOLICITUD"))
            {
                solicitud.RestaurarRevision(Ahora);
                await db.SaveChangesAsync(ct);
            }
            else
            {
                await Programar(conversacion, solicitud.AgenteOrquestadorId!.Value, null,
                    "COORDINACION", "reactivacion:" + mensaje.Id, ct);
            }
        }
        else
        {
            var anterior = ejecuciones.OrderByDescending(x => x.FechaHoraInicio).First();
            await Programar(conversacion, anterior.AgenteId, null, "MENSAJE",
                "reactivacion:" + mensaje.Id, ct);
        }
    }
}
