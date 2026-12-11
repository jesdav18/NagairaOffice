using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task RecuperarProgramacion(CancellationToken ct)
    {
        var conversaciones = await db.Set<Conversacion>().AsNoTracking()
            .Where(c => c.Estado == "ACTIVA"
                && (db.Set<Tarea>().Any(t => t.SolicitudId == c.SolicitudId
                    && t.MensajeOrigenId != null && t.Estado == "PENDIENTE"
                    && !db.Set<Ejecucion>().Any(e => e.TareaId == t.Id && e.Tipo == "TAREA"))
                || db.Set<Tarea>().Any(t => t.SolicitudId == c.SolicitudId
                    && (t.Estado == "PENDIENTE" || t.Estado == "EN_CURSO")
                    && !db.Set<Ejecucion>().Any(e => e.TareaId == t.Id
                        && (e.Estado == "PENDIENTE" || e.Estado == "EN_CURSO"
                            || e.Estado == "PAUSA_SOLICITADA" || e.Estado == "ESPERANDO_APROBACION"
                            || e.Estado == "INCIERTA"))
                    && db.Set<Ejecucion>().Any(e => e.ConversacionId == c.Id
                        && e.TareaId == t.Id && e.Tipo == "TAREA" && e.Estado == "COMPLETADA"
                        && db.Set<Ejecucion>().Any(m => m.ConversacionId == c.Id
                            && m.Tipo == "MENSAJE" && m.ClaveOperacion == "mensaje:" + e.Id)))
                || db.Set<Aprobacion>().Any(a => a.SolicitudId == c.SolicitudId
                    && a.SolicitudId != null && a.Estado == "PENDIENTE" && a.AgenteAprobadorId != null
                    && !db.Set<Ejecucion>().Any(e => e.ConversacionId == c.Id
                        && e.ClaveOperacion == "revisar:" + a.Id))))
            .Select(c => c.Id).ToArrayAsync(ct);

        foreach (var id in conversaciones)
        {
            db.ChangeTracker.Clear();
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            await Bloquear(id, ct);
            var conversacion = await db.Set<Conversacion>().AsNoTracking()
                .SingleAsync(x => x.Id == id, ct);
            if (conversacion.Estado != "ACTIVA")
            {
                continue;
            }

            await HabilitarTareas(conversacion, ct);
            await RecuperarContinuidadComunicaciones(conversacion, ct);
            var ciclo = await CargarCiclo(conversacion, ct);
            foreach (var aprobacion in ciclo.Aprobaciones.Where(x => x.Estado == "PENDIENTE"
                && x.AgenteAprobadorId.HasValue))
            {
                var clave = "revisar:" + aprobacion.Id;
                if (!ciclo.Ejecuciones.Any(x => x.ClaveOperacion == clave))
                {
                    await Programar(conversacion, aprobacion.AgenteAprobadorId!.Value,
                        null, "REVISION", clave, ct);
                }
            }

            await transaccion.CommitAsync(ct);
        }

        db.ChangeTracker.Clear();
    }
}
