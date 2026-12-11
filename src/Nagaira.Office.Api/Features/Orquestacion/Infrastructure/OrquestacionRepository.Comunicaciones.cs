using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task AplicarComunicacion(Conversacion conversacion, Ejecucion ejecucion,
        Mensaje respuesta, DecisionAgente decision, EstadoCicloOrquestacion estado, CancellationToken ct)
    {
        var agente = decision.AgenteId!.Value;
        Exigir(agente != ejecucion.AgenteId, "Una comunicacion requiere otro destinatario.");
        await Permiso(conversacion.OficinaId, ejecucion.AgenteId, "COMUNICAR", ct);
        await Permiso(conversacion.OficinaId, agente, "COMUNICAR", ct);
        await Incorporar(conversacion, agente, "Intercambio directo", respuesta.Id, ct);
        var destino = continuidadComunicacion.Destino(ejecucion, agente, estado);
        await Mensaje(conversacion, ejecucion.AgenteId, null, agente, ejecucion.Id,
            destino?.TareaId ?? ejecucion.TareaId, "DIRECTO", decision.Texto!, "directo:" + ejecucion.Id, ct);
        if (destino is not null)
        {
            await RetomarComunicacion(conversacion, destino, ejecucion, ct);
            return;
        }

        var antecedente = continuidadComunicacion.Antecedentes(ejecucion, estado.Ejecuciones)
            .Any(x => x.AgenteId == agente);
        if (!antecedente)
        {
            await Programar(conversacion, agente, null, "MENSAJE", "mensaje:" + ejecucion.Id, ct);
        }
    }

    private async Task AplicarRespuestaDirecta(Conversacion conversacion, Ejecucion ejecucion,
        DecisionAgente decision, EstadoCicloOrquestacion estado, CancellationToken ct)
    {
        Exigir(ejecucion.Tipo == "MENSAJE", "Responder es una accion de comunicacion directa.");
        await Permiso(conversacion.OficinaId, ejecucion.AgenteId, "COMUNICAR", ct);
        var emisor = continuidadComunicacion.Origen(ejecucion, estado.Ejecuciones);
        if (emisor is not null)
        {
            await Permiso(conversacion.OficinaId, emisor.AgenteId, "COMUNICAR", ct);
        }

        var destino = emisor is null ? null
            : continuidadComunicacion.Destino(ejecucion, emisor.AgenteId, estado);
        await Mensaje(conversacion, ejecucion.AgenteId, null, emisor?.AgenteId, ejecucion.Id,
            destino?.TareaId ?? emisor?.TareaId, "DIRECTO", decision.Texto!, "texto:" + ejecucion.Id, ct);
        if (destino is not null)
        {
            await RetomarComunicacion(conversacion, destino, ejecucion, ct);
        }
    }

    private async Task RetomarComunicacion(Conversacion conversacion, Ejecucion origen,
        Ejecucion respuesta, CancellationToken ct)
    {
        await Programar(conversacion, origen.AgenteId, origen.TareaId, origen.Tipo!,
            continuidadComunicacion.ClaveContinuacion(origen, respuesta), ct);
    }

    private async Task RecuperarContinuidadComunicaciones(Conversacion conversacion, CancellationToken ct)
    {
        var estado = await CargarCiclo(conversacion, ct);
        foreach (var tarea in estado.Tareas.Where(x => x.Estado is "PENDIENTE" or "EN_CURSO"))
        {
            var origen = estado.Ejecuciones.Where(x => x.Tipo == "TAREA" && x.TareaId == tarea.Id)
                .OrderByDescending(x => x.FechaHoraInicio).ThenByDescending(x => x.Id).FirstOrDefault();
            if (origen is null || origen.Estado != "COMPLETADA"
                || !continuidadComunicacion.PuedeRetomar(origen, estado))
            {
                continue;
            }

            var intercambios = estado.Ejecuciones.Where(x => x.Tipo == "MENSAJE"
                && continuidadComunicacion.Antecedentes(x, estado.Ejecuciones)
                    .Any(anterior => anterior.Id == origen.Id)).ToArray();
            if (intercambios.Length == 0 || intercambios.Any(x => x.Estado != "COMPLETADA")
                || estado.Ejecuciones.Any(x => x.TareaId == tarea.Id
                    && x.Estado is "PENDIENTE" or "EN_CURSO" or "PAUSA_SOLICITADA"
                        or "ESPERANDO_APROBACION" or "INCIERTA"))
            {
                continue;
            }

            var ids = intercambios.Select(x => x.Id).ToArray();
            var ultima = await db.Set<Mensaje>().AsNoTracking()
                .Where(x => x.ConversacionId == conversacion.Id && x.EjecucionId.HasValue
                    && ids.Contains(x.EjecucionId.Value) && x.Tipo == "ACCION_CONFIRMADA")
                .OrderByDescending(x => x.Secuencia).FirstOrDefaultAsync(ct);
            if (ultima?.EjecucionId is Guid id)
            {
                await RetomarComunicacion(conversacion, origen,
                    intercambios.Single(x => x.Id == id), ct);
            }
        }
    }
}
