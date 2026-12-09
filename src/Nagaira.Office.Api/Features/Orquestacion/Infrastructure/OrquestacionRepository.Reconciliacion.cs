using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    public async Task RecuperarResultadoConfirmadoAsync(Guid ejecucionId, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ejecucion = await db.Set<Ejecucion>().SingleAsync(x => x.Id == ejecucionId, ct);
        if (ejecucion.ConversacionId is null)
        {
            return;
        }

        await Bloquear(ejecucion.ConversacionId.Value, ct);
        await db.Entry(ejecucion).ReloadAsync(ct);
        if (ejecucion.Estado != "INCIERTA" || ejecucion.TokenArrendamiento.HasValue)
        {
            return;
        }

        var conversacion = await db.Set<Conversacion>()
            .SingleAsync(x => x.Id == ejecucion.ConversacionId, ct);
        if (conversacion.Estado is "CANCELADA" or "ACEPTADA")
        {
            return;
        }

        if (await db.Set<InvocacionHerramienta>().AnyAsync(x => x.EjecucionId == ejecucion.Id
            && (x.Estado == "EN_CURSO" || x.Estado == "INCIERTA"), ct))
        {
            return;
        }

        var ciclo = await CicloActual(ejecucion.Id, ct);
        var llamadas = await db.Set<LlamadaModelo>().AsNoTracking()
            .Where(x => x.EjecucionId == ejecucion.Id
                && (x.ClaveOperacion == ClaveCiclo("modelo", ejecucion.Id, ciclo)
                    || x.ClaveOperacion == null && ciclo == 1)).ToArrayAsync(ct);
        if (llamadas.Any(x => x.FechaHoraFin == null))
        {
            return;
        }

        var respuesta = await db.Set<Mensaje>().AsNoTracking().SingleOrDefaultAsync(x =>
            x.EjecucionId == ejecucion.Id && x.ClaveOperacion == ClaveCiclo("respuesta", ejecucion.Id, ciclo), ct);
        var claves = llamadas.Select(x => "respuesta-modelo:" + x.Id).ToArray();
        var artefacto = await db.Set<Artefacto>().AsNoTracking().Where(x =>
            x.EjecucionId == ejecucion.Id && claves.Contains(x.Nombre) && x.HashContenido != null)
            .OrderByDescending(x => x.FechaCreacion).FirstOrDefaultAsync(ct);
        var evidencia = respuesta is not null ? "mensaje:" + respuesta.Id
            : artefacto is not null ? "artefacto:" + artefacto.Id : null;
        InvocacionHerramienta? herramientaRecuperada = null;
        if (evidencia is null && llamadas.Length == 0)
        {
            var observacion = await db.Set<Mensaje>().AsNoTracking()
                .Where(x => x.EjecucionId == ejecucion.Id && x.Tipo == "RESULTADO_HERRAMIENTA"
                    && x.InvocacionHerramientaId != null)
                .OrderByDescending(x => x.Secuencia).FirstOrDefaultAsync(ct);
            if (observacion is not null)
            {
                using var anterior = System.Text.Json.JsonDocument.Parse(observacion.Contenido);
                if (anterior.RootElement.TryGetProperty("resultadoFuncional", out var resultadoAnterior)
                    && resultadoAnterior.GetString() == "Incierto")
                {
                    herramientaRecuperada = await db.Set<InvocacionHerramienta>().AsNoTracking()
                        .SingleAsync(x => x.Id == observacion.InvocacionHerramientaId, ct);
                    if (herramientaRecuperada.LeerResultado() != ResultadoFuncional.Incierto)
                    {
                        evidencia = "invocacion:" + herramientaRecuperada.Id;
                    }
                }
            }
        }

        if (evidencia is null)
        {
            return;
        }

        if (artefacto is not null)
        {
            Exigir(artefacto.Ubicacion.StartsWith("json:", StringComparison.Ordinal)
                && JsonOperacion.Hash(artefacto.Ubicacion[5..]) == artefacto.HashContenido,
                "El resultado recuperado no supera la verificacion de integridad.");
            using var contenido = System.Text.Json.JsonDocument.Parse(artefacto.Ubicacion[5..]);
            if (contenido.RootElement.TryGetProperty("resultadoGeneracion", out var generacion)
                && generacion.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                var resultado = System.Text.Json.JsonSerializer.Deserialize<
                    Nagaira.Office.Features.Router.Domain.ResultadoGeneracion>(generacion.GetRawText());
                if (resultado?.Estado == Nagaira.Office.Features.Router.Domain.EstadoGeneracion.Incierto)
                {
                    return;
                }
            }
        }

        var pausada = conversacion.Estado == "PAUSADA";
        if (ejecucion.TareaId.HasValue)
        {
            var tarea = await db.Set<Tarea>().SingleAsync(x => x.Id == ejecucion.TareaId, ct);
            if (tarea.Estado is not ("BLOQUEADA" or "PAUSADA" or "EN_CURSO" or "PENDIENTE")
                || tarea.AgenteId != ejecucion.AgenteId)
            {
                return;
            }

            tarea.RestaurarTrasResultadoConfirmado(pausada, Ahora);
        }

        ejecucion.ReconciliarResultadoConfirmado(evidencia, pausada, Ahora);
        if (conversacion.Estado == "BLOQUEADA")
        {
            conversacion.RestaurarTrasResultadoConfirmado(Ahora);
            if (conversacion.SolicitudId.HasValue)
            {
                var solicitud = await db.Set<Solicitud>().SingleAsync(x => x.Id == conversacion.SolicitudId, ct);
                solicitud.RestaurarTrasResultadoConfirmado(Ahora);
            }
        }

        await db.SaveChangesAsync(ct);
        if (herramientaRecuperada is not null)
        {
            await Mensaje(conversacion, null, null, ejecucion.AgenteId, ejecucion.Id, ejecucion.TareaId,
                "RESULTADO_HERRAMIENTA_RECONCILIADO",
                await ConstruirObservacionHerramienta(herramientaRecuperada, ct),
                "herramienta-reconciliada:" + herramientaRecuperada.Id, ct);
        }

        await Evento(ejecucion, "RESULTADO_RECONCILIADO", evidencia, ct);
        await Mensaje(conversacion, null, null, ejecucion.AgenteId, ejecucion.Id, ejecucion.TareaId,
            "RECUPERACION_CONFIRMADA", "Resultado confirmado; se reanuda desde " + evidencia,
            "resultado-reconciliado:" + ejecucion.Id + ":" + ciclo, ct);
        await transaccion.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }
}
