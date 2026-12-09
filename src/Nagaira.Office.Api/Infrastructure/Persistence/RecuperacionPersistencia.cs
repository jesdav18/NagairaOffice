using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Orquestacion.Infrastructure;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;

namespace Nagaira.Office.Infrastructure.Persistence;

public sealed class RecuperacionPersistencia(RegistroRecuperacion registro, IInvocacionHerramientaRepository herramientas,
    IRouterRepository router, OrquestacionRepository orquestacion, OfficeDbContext db,
    ILogger<RecuperacionPersistencia>? logger = null)
{
    public async Task ProcesarAsync(CancellationToken ct)
    {
        // Confirm evidence before expiring leases or admitting another model/tool operation.
        foreach (var (id, recibo) in await registro.LeerAsync<ConfirmacionHerramienta>("herramienta", ct))
            await Intentar("herramienta", id, async () =>
            {
                if (recibo.Error == "RESERVA_NO_CONFIRMADA"
                    && !await db.Set<InvocacionHerramienta>().AnyAsync(x => x.Id == id && x.OficinaId == recibo.OficinaId, ct))
                {
                    registro.Confirmar("herramienta", id, recibo);
                    return; // The reservation transaction rolled back; no external operation started.
                }
                var operacion = await herramientas.FinalizarAsync(recibo.OficinaId, id, recibo.Token, recibo.Resultado, recibo.Error, ct);
                await RecuperarTurnoVencido(operacion.EjecucionId, recibo.Fecha, ct);
                registro.Confirmar("herramienta", id, recibo);
            }, ct);
        foreach (var (id, recibo) in await registro.LeerAsync<ConfirmacionModelo>("modelo", ct))
            await Intentar("modelo", id, async () =>
            {
                if (recibo.Error == "MODELO_NO_ENVIADO" && !await db.Set<LlamadaModelo>().AnyAsync(x => x.Id == id, ct))
                {
                    registro.Confirmar("modelo", id, recibo);
                    return;
                }
                await router.FinalizarAsync(id, recibo.Estado, recibo.Error, recibo.Consumo, ct);
                var ejecucion = await db.Set<LlamadaModelo>().Where(l => l.Id == id).Select(l => l.EjecucionId).SingleAsync(ct);
                await RecuperarTurnoVencido(ejecucion, recibo.Fecha, ct);
                registro.Confirmar("modelo", id, recibo);
            }, ct);
        foreach (var (id, interrupcion) in await registro.LeerAsync<InterrupcionPersistencia>("interrupcion", ct))
            await Intentar("interrupcion", id, async () =>
            {
                await orquestacion.RecuperarInterrupcionAsync(interrupcion, ct);
                registro.Confirmar("interrupcion", id, interrupcion);
            }, ct);

        // Runs even without pending requests. Expired operations cannot occupy capacity
        // as EN_CURSO forever merely because nobody invokes another tool.
        var ahora = DateTimeOffset.UtcNow;
        var oficinas = await db.Set<InvocacionHerramienta>().AsNoTracking()
            .Where(i => i.Estado == "EN_CURSO" && i.ArrendamientoHasta <= ahora)
            .Select(i => i.OficinaId).Distinct().ToArrayAsync(ct);
        foreach (var oficina in oficinas) await herramientas.RecuperarAsync(oficina, ct);
    }

    private async Task RecuperarTurnoVencido(Guid ejecucion, DateTimeOffset fecha, CancellationToken ct)
    {
        await orquestacion.RecuperarResultadoConfirmadoAsync(ejecucion, ct);
        var e = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x => x.Id == ejecucion, ct);
        if (e.TokenArrendamiento.HasValue && e.ArrendamientoHasta <= DateTimeOffset.UtcNow)
            await orquestacion.RecuperarInterrupcionAsync(new(e.Id, e.TokenArrendamiento.Value, fecha,
                "PERSISTENCIA_RECUPERADA: resultado confirmado sin repetir la operacion."), ct);
    }

    private async Task Intentar(string tipo, Guid id, Func<Task> confirmar, CancellationToken ct)
    {
        try { await confirmar(); }
        catch (Exception ex) when (!ct.IsCancellationRequested && !FallosPersistencia.EsTransitorio(ex))
        {
            // Keep the evidence and continue with independent work; a bad receipt must
            // not stop the entire office. No payloads or secrets in operational logs.
            logger?.LogError("Confirmacion {Tipo} {Id} pendiente de revision: {Causa}", tipo, id, FallosPersistencia.Describir(ex));
            db.ChangeTracker.Clear();
        }
    }
}
