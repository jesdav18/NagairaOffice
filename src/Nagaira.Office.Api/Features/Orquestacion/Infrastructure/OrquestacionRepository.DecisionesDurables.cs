using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task PrepararDecisionDurable(Conversacion conversacion, Ejecucion ejecucion,
        Mensaje respuesta, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await Bloquear(conversacion.Id, ct);
        await ExigirTurno(ejecucion, ct);
        if (await db.Set<DecisionEstado>().AnyAsync(x => x.MensajeRespuestaId == respuesta.Id, ct))
        {
            return;
        }

        var actual = await db.Set<Conversacion>().AsNoTracking()
            .SingleAsync(x => x.Id == conversacion.Id, ct);
        if (actual.Estado != "ACTIVA")
        {
            return;
        }

        var solicitud = actual.SolicitudId.HasValue
            ? await db.Set<Solicitud>().AsNoTracking().SingleAsync(x => x.Id == actual.SolicitudId, ct)
            : null;
        var coordinador = solicitud?.AgenteOrquestadorId == ejecucion.AgenteId
            && ejecucion.Tipo == "COORDINACION";
        var ciclo = await CargarCiclo(actual, ct);
        var propuesta = ReglasDecision.Leer(respuesta.Contenido);
        var decision = cicloOrquestacion.ValidarDecision(propuesta, ejecucion, coordinador, ciclo);
        var tarea = ciclo.Tareas.SingleOrDefault(x => x.Id == ejecucion.TareaId);
        var registro = DecisionEstado.Preparar(actual.OficinaId, actual.Id, ejecucion.Id,
            respuesta.Id, solicitud?.Id, tarea?.Id, solicitud?.Version, tarea?.Version,
            respuesta.Contenido, JsonSerializer.Serialize(decision, Json), Ahora);
        db.Add(registro);
        db.Add(EfectoDecision.Preparar(registro.Id, "aplicar:" + respuesta.Id, Ahora));
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }

    private async Task ConfirmarDecisionDurable(Guid respuesta, CancellationToken ct)
    {
        var decision = await db.Set<DecisionEstado>()
            .SingleAsync(x => x.MensajeRespuestaId == respuesta, ct);
        decision.Confirmar(Ahora);
        await ResolverEfectos(decision.Id, true, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task DescartarDecisionDurable(Guid respuesta, string motivo, CancellationToken ct)
    {
        var decision = await db.Set<DecisionEstado>()
            .SingleOrDefaultAsync(x => x.MensajeRespuestaId == respuesta, ct);
        if (decision is null || decision.Estado != "PENDIENTE")
        {
            return;
        }

        decision.Descartar(motivo, Ahora);
        await ResolverEfectos(decision.Id, false, ct);
        await db.SaveChangesAsync(ct);
    }

    private async Task DescartarDecisionesEjecucion(Guid ejecucion, string motivo, CancellationToken ct)
    {
        var pendientes = await db.Set<DecisionEstado>()
            .Where(x => x.EjecucionId == ejecucion && x.Estado == "PENDIENTE").ToArrayAsync(ct);
        foreach (var decision in pendientes)
        {
            decision.Descartar(motivo, Ahora);
            await ResolverEfectos(decision.Id, false, ct);
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task ResolverEfectos(Guid decision, bool aplicado, CancellationToken ct)
    {
        var efectos = await db.Set<EfectoDecision>()
            .Where(x => x.DecisionEstadoId == decision).ToArrayAsync(ct);
        foreach (var efecto in efectos)
        {
            efecto.Resolver(aplicado, Ahora);
        }
    }
}
