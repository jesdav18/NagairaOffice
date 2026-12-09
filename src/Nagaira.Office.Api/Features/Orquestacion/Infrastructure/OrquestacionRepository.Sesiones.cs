using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.AgentRuntime.Domain;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;
using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private async Task<SesionAgente> PrepararSesion(Conversacion conversacion, Ejecucion ejecucion,
        Agente agente, string instrucciones, object herramientas, object permisos,
        CancellationToken ct)
    {
        var modelos = await (from asignacion in db.Set<AgenteModelo>()
            join modelo in db.Set<Modelo>() on asignacion.ModeloId equals modelo.Id
            where asignacion.AgenteId == agente.Id && asignacion.Activo && modelo.Activo
            orderby modelo.Id
            select new
            {
                modelo.Id,
                modelo.ProveedorId,
                modelo.Identificador,
                modelo.VentanaContexto,
                modelo.MaxTokensSalida,
                modelo.ConfiguracionRuntime,
                asignacion.Prioridad,
                asignacion.Predeterminado
            }).AsNoTracking().ToArrayAsync(ct);
        var modeloIds = modelos.Select(x => x.Id).ToArray();
        var capacidadesModelos = await (from relacion in db.Set<ModeloCapacidad>()
            join capacidad in db.Set<Capacidad>() on relacion.CapacidadId equals capacidad.Id
            where modeloIds.Contains(relacion.ModeloId)
            orderby relacion.ModeloId, capacidad.Codigo
            select new { relacion.ModeloId, capacidad.Codigo }).AsNoTracking().ToArrayAsync(ct);
        var politicaAgente = agente.PoliticaEnrutamientoId.HasValue
            ? await db.Set<PoliticaEnrutamiento>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == agente.PoliticaEnrutamientoId, ct)
            : null;
        var politicaOficinaId = await db.Oficinas.Where(x => x.Id == conversacion.OficinaId)
            .Select(x => x.PoliticaEnrutamientoId).SingleAsync(ct);
        var politicaRouter = politicaAgente ?? (politicaOficinaId.HasValue
            ? await db.Set<PoliticaEnrutamiento>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.Id == politicaOficinaId, ct)
            : null);
        var politicaOperativa = await Politica(conversacion.PoliticaOrquestacionId, ct);
        var huella = JsonOperacion.Hash(JsonSerializer.Serialize(new
        {
            instrucciones,
            protocolo = Protocolo,
            agente.PoliticaEnrutamientoId,
            conversacion.PoliticaOrquestacionId,
            ejecucion.EntornoEjecucionId,
            ejecucion.VersionEntorno,
            ejecucion.InstanciaEntornoReferencia,
            modelos,
            capacidadesModelos,
            politicaRouter,
            politicaOperativa,
            herramientas,
            permisos
        }, Json));
        var alcance = ejecucion.TareaId.HasValue
            ? "tarea:" + ejecucion.TareaId.Value
            : ejecucion.Tipo == "REVISION" ? ejecucion.ClaveOperacion! : ejecucion.Tipo!;
        var sesion = await db.Set<SesionAgente>().SingleOrDefaultAsync(x =>
            x.ConversacionId == conversacion.Id && x.AgenteId == agente.Id
                && x.Alcance == alcance && x.Estado == "ACTIVA", ct);
        if (sesion is not null && sesion.HuellaConfiguracion != huella)
        {
            sesion.Cerrar("CONFIGURACION_EFECTIVA_MODIFICADA", Ahora);
            await db.SaveChangesAsync(ct);
            sesion = null;
        }

        if (sesion is null)
        {
            sesion = SesionAgente.Crear(conversacion.OficinaId, conversacion.Id,
                agente.Id, ejecucion.TareaId, alcance, huella, Ahora);
            db.Add(sesion);
        }

        var actual = await db.Set<Ejecucion>().SingleAsync(x => x.Id == ejecucion.Id, ct);
        await db.Entry(actual).ReloadAsync(ct);
        actual.AsociarSesion(sesion.Id);
        await db.SaveChangesAsync(ct);
        return sesion;
    }

    private async Task ConfirmarCheckpointSesion(Ejecucion ejecucion, Mensaje mensaje,
        CancellationToken ct)
    {
        var sesionId = await db.Set<Ejecucion>().Where(x => x.Id == ejecucion.Id)
            .Select(x => x.SesionId).SingleAsync(ct);
        if (sesionId is null)
        {
            return;
        }

        var sesion = await db.Set<SesionAgente>().SingleAsync(x => x.Id == sesionId, ct);
        if (sesion.Estado != "ACTIVA")
        {
            return;
        }

        var modelo = await (from llamada in db.Set<LlamadaModelo>()
            join candidato in db.Set<Modelo>() on llamada.ModeloId equals candidato.Id
            where llamada.EjecucionId == ejecucion.Id && llamada.FechaHoraFin != null
            orderby llamada.FechaHoraFin descending
            select new { candidato.Id, candidato.ProveedorId }).FirstOrDefaultAsync(ct);
        sesion.ConfirmarCheckpoint(mensaje.Id, mensaje.Secuencia!.Value,
            modelo?.Id, modelo?.ProveedorId);
        await db.SaveChangesAsync(ct);
    }

    private async Task CerrarSesiones(Conversacion conversacion, string motivo, CancellationToken ct)
    {
        var sesiones = await db.Set<SesionAgente>().Where(x =>
            x.ConversacionId == conversacion.Id && x.Estado == "ACTIVA").ToArrayAsync(ct);
        foreach (var sesion in sesiones)
        {
            sesion.Cerrar(motivo, Ahora);
        }

        await db.SaveChangesAsync(ct);
    }
}
