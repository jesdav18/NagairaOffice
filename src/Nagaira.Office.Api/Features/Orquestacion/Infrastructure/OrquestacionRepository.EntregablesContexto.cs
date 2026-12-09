using Nagaira.Office.Features.Orquestacion.Domain;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task<IReadOnlyList<object>> EntregablesContexto(Conversacion conversacion,
        Ejecucion ejecucion, CancellationToken ct)
    {
        if (conversacion.SolicitudId is null)
        {
            return [];
        }

        var tareas = await db.Set<Tarea>().AsNoTracking()
            .Where(x => x.SolicitudId == conversacion.SolicitudId).ToArrayAsync(ct);
        var predecesoras = ejecucion.TareaId.HasValue
            ? await db.Set<DependenciaTarea>().AsNoTracking()
                .Where(x => x.TareaId == ejecucion.TareaId)
                .Select(x => x.TareaPredecesoraId).ToArrayAsync(ct)
            : [];
        var revisionId = ReferenciaRevision.Leer(ejecucion.ClaveOperacion);
        var revisionesAsignadas = await db.Set<Aprobacion>().AsNoTracking()
            .Where(x => x.SolicitudId == conversacion.SolicitudId && x.Estado == "PENDIENTE"
                && x.AgenteAprobadorId == ejecucion.AgenteId && x.ArtefactoId != null
                && ejecucion.Tipo == "REVISION"
                && revisionId == x.Id)
            .Select(x => x.ArtefactoId!.Value).ToArrayAsync(ct);
        var alcance = tareas.Where(x => ejecucion.Tipo == "COORDINACION"
                || x.Id == ejecucion.TareaId
                || ejecucion.TareaId != null && x.TareaPadreId == ejecucion.TareaId
                || predecesoras.Contains(x.Id))
            .Select(x => x.Id).ToArray();
        var subordinadas = tareas.Where(x => ejecucion.Tipo == "COORDINACION"
                || ejecucion.TareaId != null && x.TareaPadreId == ejecucion.TareaId)
            .Select(x => x.Id).ToArray();
        var entregas = await (from artefacto in db.Set<Artefacto>()
            join aprobacion in db.Set<Aprobacion>() on artefacto.Id equals aprobacion.ArtefactoId
            join mensaje in db.Set<Mensaje>() on artefacto.EjecucionId equals mensaje.EjecucionId
            where artefacto.SolicitudId == conversacion.SolicitudId
                && artefacto.OficinaId == conversacion.OficinaId
                && artefacto.Tipo == "TEXTO" && artefacto.HashContenido != null
                && artefacto.Ubicacion == "mensaje:" + mensaje.Id
                && (artefacto.TareaId != null && alcance.Contains(artefacto.TareaId.Value)
                    || artefacto.TareaId == null && ejecucion.Tipo == "COORDINACION"
                    || revisionesAsignadas.Contains(artefacto.Id))
                && (aprobacion.Estado == "APROBADA" || artefacto.TareaId == ejecucion.TareaId
                    || revisionesAsignadas.Contains(artefacto.Id)
                    || aprobacion.Estado == "RECHAZADA" && artefacto.TareaId != null
                        && subordinadas.Contains(artefacto.TareaId.Value))
            select new
            {
                artefacto.Id,
                artefacto.TareaId,
                artefacto.EjecucionId,
                artefacto.HashContenido,
                artefacto.FechaCreacion,
                artefacto.ContratoFinalizacionId,
                artefacto.RevisionEntregable,
                artefacto.Evidencias,
                aprobacion.Estado,
                mensaje.Contenido
            }).AsNoTracking().ToArrayAsync(ct);
        var idsContratos = entregas.Where(x => x.ContratoFinalizacionId.HasValue)
            .Select(x => x.ContratoFinalizacionId!.Value).Distinct().ToArray();
        var contratos = await db.Set<ContratoFinalizacion>().AsNoTracking()
            .Where(x => idsContratos.Contains(x.Id)).ToDictionaryAsync(x => x.Id, ct);
        var resultado = new List<object>();
        foreach (var entrega in entregas.GroupBy(x => x.TareaId)
            .Select(x => x.OrderByDescending(y => y.FechaCreacion).First()))
        {
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(entrega.Contenido)));
            Exigir(hash == entrega.HashContenido, "El entregable no supera la verificacion de integridad.");
            resultado.Add(new
            {
                artefactoId = entrega.Id,
                entrega.TareaId,
                entrega.EjecucionId,
                estadoRevision = entrega.Estado,
                entrega.HashContenido,
                entrega.RevisionEntregable,
                evidencias = JsonSerializer.Deserialize<Guid[]>(entrega.Evidencias ?? "[]"),
                contrato = entrega.ContratoFinalizacionId.HasValue
                    ? contratos.GetValueOrDefault(entrega.ContratoFinalizacionId.Value) : null,
                datosNoConfiables = JsonSerializer.Deserialize<JsonElement>(entrega.Contenido)
            });
        }

        return resultado;
    }
}
