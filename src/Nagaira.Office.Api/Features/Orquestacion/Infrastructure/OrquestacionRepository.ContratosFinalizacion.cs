using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task<ContratoFinalizacion?> PrepararContrato(Conversacion conversacion,
        Ejecucion ejecucion, CancellationToken ct)
    {
        if (conversacion.SolicitudId is null || ejecucion.Tipo is not ("TAREA" or "COORDINACION"))
        {
            return null;
        }

        var solicitud = await db.Set<Solicitud>().AsNoTracking()
            .SingleAsync(x => x.Id == conversacion.SolicitudId, ct);
        var tarea = ejecucion.TareaId.HasValue
            ? await db.Set<Tarea>().AsNoTracking().SingleAsync(x => x.Id == ejecucion.TareaId, ct)
            : null;
        var politica = await Politica(conversacion.PoliticaOrquestacionId, ct);
        var correcciones = await db.Set<Mensaje>().AsNoTracking()
            .Where(x => x.ConversacionId == conversacion.Id && x.TareaId == ejecucion.TareaId
                && x.Tipo == "CORRECCION").OrderBy(x => x.Secuencia)
            .Select(x => new { x.Id, x.Contenido }).ToArrayAsync(ct);
        var revisiones = await db.Set<Aprobacion>().AsNoTracking()
            .Where(x => x.SolicitudId == solicitud.Id && x.TareaId == ejecucion.TareaId
                && x.Estado == "RECHAZADA" && x.InvocacionHerramientaId == null)
            .OrderBy(x => x.FechaDecision).ThenBy(x => x.Id)
            .Select(x => new { x.Id, x.ArtefactoId, x.Motivo }).ToArrayAsync(ct);
        var objetivo = tarea?.Descripcion ?? solicitud.Descripcion!;
        var criterios = tarea?.CriteriosAceptacion ?? objetivo;
        var fuentes = JsonSerializer.Serialize(new
        {
            solicitudId = solicitud.Id,
            tareaId = tarea?.Id,
            correcciones,
            revisiones
        }, Json);
        var modo = tarea is null ? politica.ModoAceptacionSolicitud : politica.ModoAceptacionTareas;
        var huella = JsonOperacion.Hash(JsonSerializer.Serialize(new
        {
            objetivo,
            criterios,
            fuentes,
            politica.Id,
            modo,
            politica.ExigirRevisorDistinto
        }, Json));
        var ultimo = await db.Set<ContratoFinalizacion>()
            .Where(x => x.SolicitudId == solicitud.Id && x.TareaId == ejecucion.TareaId)
            .OrderByDescending(x => x.Revision).FirstOrDefaultAsync(ct);
        if (ultimo?.Huella == huella)
        {
            return ultimo;
        }

        var contrato = ContratoFinalizacion.Crear(conversacion.OficinaId, solicitud.Id,
            ejecucion.TareaId, politica.Id, ultimo, objetivo, criterios, fuentes, huella,
            modo, politica.ExigirRevisorDistinto, Ahora);
        db.Add(contrato);
        await db.SaveChangesAsync(ct);
        return contrato;
    }

    private async Task VincularEntrega(Conversacion conversacion, Ejecucion ejecucion,
        Artefacto artefacto, DecisionAgente decision, CancellationToken ct)
    {
        var entrada = await db.Set<Mensaje>().AsNoTracking()
            .Where(x => x.EjecucionId == ejecucion.Id && x.Tipo == "ENTRADA")
            .OrderByDescending(x => x.Secuencia).FirstAsync(ct);
        using var datos = JsonDocument.Parse(entrada.Contenido);
        var vigente = await PrepararContrato(conversacion, ejecucion, ct);
        Exigir(vigente is not null, "La entrega requiere un contrato de finalizacion.");
        if (datos.RootElement.TryGetProperty("contratoFinalizacion", out var contratoEntrada)
            && contratoEntrada.ValueKind == JsonValueKind.Object)
        {
            Exigir(contratoEntrada.GetProperty("id").GetGuid() == vigente!.Id,
                "El contrato cambio desde que se preparo el contexto. Revisa los criterios vigentes.");
        }

        Exigir(decision.ContratoId is null || decision.ContratoId == vigente!.Id,
            "La entrega identifica un contrato diferente del vigente.");
        var evidencias = (decision.Evidencias ?? []).Distinct().ToArray();
        var ciclo = await CargarCiclo(conversacion, ct);
        cicloOrquestacion.ValidarEvidencias(evidencias, ejecucion, ciclo);
        var anterior = await db.Set<Artefacto>().AsNoTracking()
            .Where(x => x.SolicitudId == conversacion.SolicitudId && x.TareaId == ejecucion.TareaId
                && x.ContratoFinalizacionId != null)
            .OrderByDescending(x => x.RevisionEntregable).FirstOrDefaultAsync(ct);
        artefacto.ConfigurarEntrega(vigente!.Id, anterior?.Id,
            (anterior?.RevisionEntregable ?? 0) + 1, JsonSerializer.Serialize(evidencias));
    }
}
