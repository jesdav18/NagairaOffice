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
        var dependencias = await db.Set<DependenciaTarea>().AsNoTracking()
            .Where(x => x.SolicitudId == conversacion.SolicitudId).ToArrayAsync(ct);
        var aprobaciones = await db.Set<Aprobacion>().AsNoTracking()
            .Where(x => x.SolicitudId == conversacion.SolicitudId
                && x.OficinaId == conversacion.OficinaId).ToArrayAsync(ct);
        var contexto = contextoEntregables.Resolver(ejecucion, tareas, dependencias, aprobaciones);
        var alcance = contexto.Tareas;
        var propias = contexto.Propias;
        var subordinadas = contexto.Subordinadas;
        var revisionesAsignadas = contexto.Revisiones;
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
                && aprobacion.SolicitudId == conversacion.SolicitudId
                && aprobacion.OficinaId == conversacion.OficinaId
                && (aprobacion.Estado == "APROBADA"
                    || artefacto.TareaId == null && ejecucion.Tipo == "COORDINACION"
                    || artefacto.TareaId != null && propias.Contains(artefacto.TareaId.Value)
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
            .Select(x => x.OrderByDescending(y => revisionesAsignadas.Contains(y.Id))
                .ThenByDescending(y => y.FechaCreacion).ThenByDescending(y => y.Id).First()))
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
