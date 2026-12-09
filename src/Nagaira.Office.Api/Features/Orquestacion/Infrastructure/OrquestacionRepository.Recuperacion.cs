using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    public async Task RecuperarInterrupcionAsync(InterrupcionPersistencia interrupcion, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x => x.Id == interrupcion.EjecucionId, ct);
        await Bloquear(e.ConversacionId!.Value, ct);
        e = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x => x.Id == e.Id, ct);
        // A committed terminal decision, cancellation or a new owner must never be undone.
        if (e.TokenArrendamiento != interrupcion.Token || e.Estado is not ("EN_CURSO" or "PAUSA_SOLICITADA"))
            return;
        var c = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == e.ConversacionId, ct);
        var estado = CicloOrquestacion.EstadoTrasSuspension(c.Estado, e.Estado);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "Ejecuciones" SET "Estado"={estado},"TokenArrendamiento"=NULL,"ArrendamientoHasta"=NULL
            WHERE "Id"={e.Id} AND "TokenArrendamiento"={interrupcion.Token}
            """, ct);
        await CompletarFechaCierre(e.Id, ct);
        // End active processing at the interruption, not after the database outage.
        db.Add(EventoEjecucion.Crear(new(e.Id, "PAUSA", interrupcion.Causa), interrupcion.Fecha));
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }
}
