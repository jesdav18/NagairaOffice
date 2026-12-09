using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task AplicarDelegacion(Conversacion conversacion, Ejecucion ejecucion,
        Mensaje respuesta, DecisionAgente decision, PoliticaOrquestacion politica, CancellationToken ct)
    {
        Exigir(conversacion.SolicitudId.HasValue, "La delegacion requiere una solicitud.");
        await Permiso(conversacion.OficinaId, ejecucion.AgenteId, "ORQUESTAR", ct);
        var ciclo = await CargarCiclo(conversacion, ct);
        var encargos = planes.Ordenar(decision, ejecucion.TareaId, ciclo.Tareas, ciclo.Dependencias);
        Exigir(encargos.Count <= politica.MaxDelegaciones, "El plan excede el limite de delegaciones.");
        var tareas = ciclo.Tareas.ToList();
        var dependencias = ciclo.Dependencias.ToList();
        var porCodigo = new Dictionary<string, Tarea>(StringComparer.Ordinal);
        var creadas = 0;
        for (var indice = 0; indice < encargos.Count; indice++)
        {
            var encargo = encargos[indice];
            await Permiso(conversacion.OficinaId, encargo.AgenteId, "EJECUTAR_TAREA", ct);
            var predecesoras = (encargo.Dependencias ?? [])
                .Concat((encargo.DependenciasPlan ?? []).Select(codigo => porCodigo[codigo].Id))
                .Distinct().ToArray();
            var estado = ciclo with { Tareas = tareas, Dependencias = dependencias };
            var tarea = planes.BuscarEquivalente(encargo, ejecucion.TareaId, predecesoras, estado);
            if (tarea is null)
            {
                Exigir(tareas.Count < politica.MaxDelegaciones, "Limite de delegaciones alcanzado.");
                await Incorporar(conversacion, encargo.AgenteId, decision.Texto!, respuesta.Id, ct);
                tarea = Tarea.Crear(new(conversacion.OficinaId, conversacion.SolicitudId!.Value,
                    ejecucion.TareaId, encargo.AgenteId,
                    encargo.Texto[..Math.Min(160, encargo.Texto.Length)], encargo.Texto,
                    0, "PENDIENTE", null), Ahora);
                tarea.ConfigurarOrquestacion(encargo.Criterios, respuesta.Id, indice);
                await grafos.ValidarPadreAsync(tarea, ct);
                db.Add(tarea);
                await db.SaveChangesAsync(ct);
                foreach (var predecesora in predecesoras)
                {
                    var dependencia = DependenciaTarea.Crear(new(conversacion.OficinaId,
                        tarea.Id, predecesora, "ACEPTADA", conversacion.SolicitudId!.Value), Ahora);
                    await grafos.ValidarDependenciaAsync(dependencia, ct);
                    db.Add(dependencia);
                    dependencias.Add(dependencia);
                    await db.SaveChangesAsync(ct);
                }

                tareas.Add(tarea);
                creadas++;
            }

            porCodigo.Add(encargo.Codigo, tarea);
        }

        Exigir(creadas > 0 || porCodigo.Values.Any(x => x.Estado is "PENDIENTE" or "EN_CURSO" or "EN_REVISION"),
            "El plan ya existe y no tiene resultados pendientes. Utiliza sus entregables o correcciones.");
        await HabilitarTareas(conversacion, ct);
        await Mensaje(conversacion, null, null, ejecucion.AgenteId, ejecucion.Id, ejecucion.TareaId,
            "PLAN_CONFIRMADO", JsonSerializer.Serialize(porCodigo.Select(x => new
            {
                codigo = x.Key,
                tareaId = x.Value.Id,
                agenteId = x.Value.AgenteId,
                tareaPadreId = x.Value.TareaPadreId
            }), Json), "plan:" + respuesta.Id, ct);
        await Mensaje(conversacion, null, null, ejecucion.AgenteId, ejecucion.Id, ejecucion.TareaId,
            "ESPERA_RESULTADOS", "El trabajo delegado conserva su plan y espera resultados.",
            "espera-resultados:" + ejecucion.Id, ct);
    }

    private async Task CoordinarTareaPadre(Conversacion conversacion, Guid tareaId,
        string causa, CancellationToken ct)
    {
        var tarea = await db.Set<Tarea>().AsNoTracking().SingleAsync(x => x.Id == tareaId, ct);
        if (!tarea.TareaPadreId.HasValue)
        {
            return;
        }

        var padre = await db.Set<Tarea>().AsNoTracking()
            .SingleAsync(x => x.Id == tarea.TareaPadreId, ct);
        if (padre.Estado is not ("PENDIENTE" or "EN_CURSO") || padre.AgenteId is null)
        {
            return;
        }

        var estado = await CargarCiclo(conversacion, ct);
        if (cicloOrquestacion.DebeRetomarTarea(estado, padre))
        {
            await Programar(conversacion, padre.AgenteId.Value, padre.Id, "TAREA", causa, ct);
        }
    }
}
