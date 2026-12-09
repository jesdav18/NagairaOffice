using System.Text.Json;
using System.Text;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
namespace Nagaira.Office.Features.Orquestacion.Infrastructure;
public sealed partial class OrquestacionRepository
{
    private async Task AplicarRespuesta(Conversacion original,Ejecucion e,Mensaje response,CancellationToken ct)
    {
        db.ChangeTracker.Clear();await using var tx=await db.Database.BeginTransactionAsync(ct);await Bloquear(original.Id,ct);await ExigirTurno(e,ct);
        var c=await db.Set<Conversacion>().AsNoTracking().SingleAsync(x=>x.Id==original.Id,ct);
        if(c.Estado is "PAUSADA" or "CANCELADA"){
            var state=c.Estado=="PAUSADA"?"PAUSADA":"CANCELADA";
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"={state},"FechaHoraPausa"={Ahora},"TokenArrendamiento"=NULL,"ArrendamientoHasta"=NULL WHERE "Id"={e.Id}""",ct);
            await Evento(e,state=="PAUSADA"?"PAUSA":"FIN",state,ct);await tx.CommitAsync(ct);return;
        }
        Exigir(c.Estado=="ACTIVA","La conversacion no admite decisiones.");
        var s=c.SolicitudId.HasValue?await db.Set<Solicitud>().AsNoTracking().SingleAsync(x=>x.Id==c.SolicitudId,ct):null;
        var p=await Politica(c.PoliticaOrquestacionId,ct);
        var coordinator=s?.AgenteOrquestadorId==e.AgenteId&&e.Tipo=="COORDINACION";
        if(coordinator){
            var input=await db.Set<Mensaje>().Where(m=>m.EjecucionId==e.Id&&m.Tipo=="ENTRADA").OrderByDescending(m=>m.Secuencia).FirstAsync(ct);
            using var data=JsonDocument.Parse(input.Contenido);
            if(data.RootElement.GetProperty("version").GetInt64()!=s!.Version){
                await Evento(e,"DECISION_OBSOLETA","Se conserva la respuesta; se vuelve a evaluar el estado actual.",ct);
                var estadoActual = await CargarCiclo(c, ct);
                if (CicloOrquestacion.DebeEsperarCoordinacion(estadoActual, e))
                {
                    await RegistrarEsperaResultados(c, e, null, response, ct);
                }
                else
                {
                    await TerminarEjecucion(e, ct);
                    await Programar(c, e.AgenteId, null, "COORDINACION", "reevaluar:" + e.Id, ct);
                }

                await tx.CommitAsync(ct);
                return;
            }
        }
        var d=ReglasDecision.Leer(response.Contenido);
        await UsuarioActivo(c.OficinaId,c.UsuarioCreadorId!.Value,ct);
        var estadoCiclo = await CargarCiclo(c, ct);
        d = CicloOrquestacion.ValidarDecision(d, e, coordinator, estadoCiclo);
        if (d.Accion == "esperar")
        {
            await RegistrarEsperaResultados(c, e, d, response, ct);
            await tx.CommitAsync(ct);
            return;
        }

        if (d.Accion == "bloquear")
        {
            await CerrarDecisionBloqueada(c, e, response, d.Texto!, ct);
            await tx.CommitAsync(ct);
            return;
        }

        switch(d.Accion)
        {
            case "incorporar":
                Exigir(coordinator,"Solo el coordinador puede incorporar participantes al plan.");await Permiso(c.OficinaId,e.AgenteId,"ORQUESTAR",ct);
                await Permiso(c.OficinaId,d.AgenteId!.Value,"EJECUTAR_TAREA",ct);
                Exigir(!await db.Set<SolicitudAgente>().AnyAsync(x => x.SolicitudId == c.SolicitudId
                    && x.AgenteId == d.AgenteId && x.EstadoParticipacion == "ACTIVA", ct),
                    "El agente ya participa en la solicitud. Decide el siguiente paso sin incorporarlo otra vez.");
                await Incorporar(c,d.AgenteId.Value,d.Texto!,response.Id,ct);
                await Programar(c,e.AgenteId,null,"COORDINACION","seguir:"+e.Id,ct);break;
            case "delegar":
                Exigir(coordinator,"Solo el coordinador puede crear tareas.");await Permiso(c.OficinaId,e.AgenteId,"ORQUESTAR",ct);
                await Permiso(c.OficinaId,d.AgenteId!.Value,"EJECUTAR_TAREA",ct);
                Exigir(await db.Set<Tarea>().CountAsync(t=>t.SolicitudId==s!.Id,ct)<p.MaxDelegaciones,"Limite de delegaciones alcanzado.");
                await Incorporar(c,d.AgenteId.Value,"Resolver el encargo delegado",response.Id,ct);
                var t=Tarea.Crear(new(c.OficinaId,s!.Id,null,d.AgenteId,d.Texto![..Math.Min(160,d.Texto!.Length)],d.Texto,0,"PENDIENTE",null),Ahora);
                t.ConfigurarOrquestacion(d.Criterios,response.Id,0);db.Add(t);await db.SaveChangesAsync(ct);
                foreach(var predecessor in (d.Dependencias ?? []).Distinct()){
                    Exigir(await db.Set<Tarea>().AnyAsync(x=>x.Id==predecessor&&x.SolicitudId==s!.Id,ct),"Dependencia fuera de la solicitud.");
                    var dependency=DependenciaTarea.Crear(new(c.OficinaId,t.Id,predecessor,"ACEPTADA",s.Id),Ahora);
                    await grafos.ValidarDependenciaAsync(dependency,ct);db.Add(dependency);await db.SaveChangesAsync(ct);
                }
                await HabilitarTareas(c, ct);
                await Mensaje(c, null, null, e.AgenteId, e.Id, t.Id, "ESPERA_RESULTADOS",
                    "La coordinacion espera el resultado y la revision del encargo delegado.",
                    "espera-resultados:" + e.Id, ct);
                break;
            case "corregir":
                Exigir(coordinator,"Solo el coordinador puede solicitar correcciones.");await Permiso(c.OficinaId,e.AgenteId,"ORQUESTAR",ct);
                var correction=await db.Set<Tarea>().AsNoTracking().SingleOrDefaultAsync(t=>t.Id==d.TareaId&&t.SolicitudId==s!.Id,ct)??throw new DomainValidationException("Tarea fuera de la solicitud.");
                Exigir(correction.Estado=="REQUIERE_CAMBIOS","La tarea no requiere cambios.");
                var corrections=await db.Set<Ejecucion>().CountAsync(x=>x.TareaId==correction.Id&&x.Tipo=="TAREA"&&x.ClaveOperacion!.StartsWith("corregir:"),ct);
                Exigir(corrections<p.MaxCorreccionesPorTarea,"Limite de correcciones alcanzado.");
                await Permiso(c.OficinaId,correction.AgenteId!.Value,"EJECUTAR_TAREA",ct);
                await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Tareas" SET "Estado"='PENDIENTE',"FechaModificacion"={Ahora} WHERE "Id"={correction.Id}""",ct);
                await Mensaje(c,e.AgenteId,null,correction.AgenteId,e.Id,correction.Id,"CORRECCION",d.Texto!,"correccion:"+e.Id,ct);
                await Programar(c,correction.AgenteId.Value,correction.Id,"TAREA","corregir:"+e.Id,ct);break;
            case "comunicar":
                await Permiso(c.OficinaId,e.AgenteId,"COMUNICAR",ct);await Permiso(c.OficinaId,d.AgenteId!.Value,"COMUNICAR",ct);
                await Incorporar(c,d.AgenteId.Value,"Intercambio directo",response.Id,ct);
                await Mensaje(c,e.AgenteId,null,d.AgenteId,null,null,"DIRECTO",d.Texto!,"directo:"+e.Id,ct);
                await Programar(c,d.AgenteId.Value,null,"MENSAJE","mensaje:"+e.Id,ct);break;
            case "responder":
                Exigir(e.Tipo=="MENSAJE","Responder es una accion de comunicacion directa.");await Permiso(c.OficinaId,e.AgenteId,"COMUNICAR",ct);
                Ejecucion? sender=null;
                if(e.ClaveOperacion?.StartsWith("mensaje:")==true&&Guid.TryParse(e.ClaveOperacion[8..],out var senderId))
                    sender=await db.Set<Ejecucion>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==senderId&&x.ConversacionId==c.Id,ct);
                await Mensaje(c,e.AgenteId,null,sender?.AgenteId,e.Id,sender?.TareaId,"DIRECTO",d.Texto!,"texto:"+e.Id,ct);
                if(sender is not null&&sender.Tipo!="MENSAJE")await Programar(c,sender.AgenteId,sender.TareaId,sender.Tipo!,"comunicacion:"+e.Id,ct);
                break;
            case "entregar":
                Exigir(coordinator||e.Tipo=="TAREA","Esta ejecucion no produce entregables de trabajo.");
                await Permiso(c.OficinaId,e.AgenteId,coordinator?"ORQUESTAR":"EJECUTAR_TAREA",ct);
                if(coordinator)Exigir(!await db.Set<Tarea>().AnyAsync(t=>t.SolicitudId==s!.Id&&t.Estado!="ACEPTADA",ct),"Quedan tareas sin aceptar.");
                var artifact=Artefacto.Crear(new(c.OficinaId,c.SolicitudId,e.TareaId,e.Id,coordinator?"Entrega final":"Entregable","TEXTO","mensaje:"+response.Id),Ahora);
                artifact.ConfigurarOrquestacion(Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(response.Contenido))));db.Add(artifact);await db.SaveChangesAsync(ct);
                if(e.TareaId.HasValue)await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Tareas" SET "Estado"='EN_REVISION',"FechaModificacion"={Ahora} WHERE "Id"={e.TareaId}""",ct);
                else await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Solicitudes" SET "Estado"='EN_REVISION',"FechaModificacion"={Ahora} WHERE "Id"={s!.Id}""",ct);
                await NuevaAprobacion(c,e,coordinator?"ACEPTAR_SOLICITUD":"ACEPTAR_TAREA",d.Texto!,artifact.Id,d.AgenteId,coordinator?p.ModoAceptacionSolicitud:p.ModoAceptacionTareas,p.ExigirRevisorDistinto,ct);break;
            case "solicitar_aprobacion":
                await Permiso(c.OficinaId,e.AgenteId,"SOLICITAR_APROBACION",ct);
                Exigir(d.AccionAutorizada is not ("ACEPTAR_TAREA" or "ACEPTAR_SOLICITUD"),"La aceptacion requiere un entregable concreto.");
                await NuevaAprobacion(c,e,d.AccionAutorizada!,d.Texto!,null,null,"USUARIO",false,ct);break;
            case "aprobar":case "rechazar":
                var approval=await db.Set<Aprobacion>().SingleOrDefaultAsync(a=>a.Id==d.AprobacionId&&a.OficinaId==c.OficinaId,ct)??throw new DomainValidationException("Aprobacion no disponible.");
                Exigir(approval.SolicitudId==c.SolicitudId&&c.SolicitudId!=null&&approval.AgenteAprobadorId==e.AgenteId,"Este agente no es el revisor asignado.");
                await Permiso(c.OficinaId,e.AgenteId,"REVISAR",ct);await Permiso(c.OficinaId,e.AgenteId,"ACEPTAR",ct);
                await Resolver(c,approval,d.Accion=="aprobar",d.Texto!,null,e.AgenteId,ct);break;
        }
        // Solo se registra despues de aplicar la decision; las obsoletas y rechazadas no llegan aqui.
        var tareaCreada = d.Accion == "delegar"
            ? await db.Set<Tarea>().AsNoTracking().SingleAsync(x => x.MensajeOrigenId == response.Id, ct) : null;
        var decisionConfirmada = tareaCreada is null
            ? JsonSerializer.Deserialize<JsonElement>(response.Contenido)
            : JsonSerializer.SerializeToElement(new { accion = d.Accion, agenteId = d.AgenteId,
                tareaId = tareaCreada.Id, parametrosReferencia = "tareas:descripcion,criteriosAceptacion,dependencias" }, Json);
        var confirmacion = await Mensaje(c, e.AgenteId, null, e.AgenteId, e.Id, e.TareaId, "ACCION_CONFIRMADA",
            JsonSerializer.Serialize(new { decision = decisionConfirmada, resultado = "APLICADA", respuestaId = response.Id }, Json),
            "accion-confirmada:" + e.Id, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Mensajes" SET "FormatoContenido"='JSON' WHERE "Id"={confirmacion.Id}""", ct);
        if(s is not null)await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Solicitudes" SET "Version"="Version"+1,"FechaModificacion"={Ahora} WHERE "Id"={s.Id}""",ct);
        await TerminarEjecucion(e,ct);await tx.CommitAsync(ct);db.ChangeTracker.Clear();
    }
    private async Task TerminarEjecucion(Ejecucion e,CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='COMPLETADA',"FechaHoraFin"={Ahora},"TokenArrendamiento"=NULL,"ArrendamientoHasta"=NULL WHERE "Id"={e.Id}""",ct);
        await Evento(e,"FIN","Procesamiento tecnico completado; no implica aceptacion.",ct);
    }
    private async Task HabilitarTareas(Conversacion c,CancellationToken ct)
    {
        var tasks=await db.Set<Tarea>().AsNoTracking().Where(t=>t.SolicitudId==c.SolicitudId&&t.Estado=="PENDIENTE").ToArrayAsync(ct);
        foreach(var t in tasks){
            var unmet=await (from d in db.Set<DependenciaTarea>() join predecessor in db.Set<Tarea>() on d.TareaPredecesoraId equals predecessor.Id where d.TareaId==t.Id&&predecessor.Estado!="ACEPTADA" select d).AnyAsync(ct);
            if(!unmet){await Programar(c,t.AgenteId!.Value,t.Id,"TAREA","tarea:"+t.Id,ct);}
        }
    }
    private async Task NuevaAprobacion(Conversacion c,Ejecucion e,string action,string parameters,Guid? artifact,Guid? reviewer,string mode,bool independent,CancellationToken ct)
    {
        if(mode=="AGENTE"){
            Exigir(reviewer.HasValue,"Selecciona un agente revisor autorizado.");await Permiso(c.OficinaId,reviewer!.Value,"REVISAR",ct);await Permiso(c.OficinaId,reviewer.Value,"ACEPTAR",ct);
            Exigir(!independent||reviewer!=e.AgenteId,"El productor no puede aceptar su propio entregable.");await Incorporar(c,reviewer.Value,"Revision del entregable",null,ct);
        }else reviewer=null;
        var a=Aprobacion.Crear(new(c.OficinaId,e.TareaId,e.Id,e.AgenteId,reviewer,action,null,"PENDIENTE",null),Ahora);
        a.ConfigurarOrquestacion(c.SolicitudId,null,artifact,"aprobacion:"+e.Id,parameters);db.Add(a);await db.SaveChangesAsync(ct);
        if(reviewer.HasValue)await Programar(c,reviewer.Value,null,"REVISION","revisar:"+a.Id,ct);
    }
    private async Task Resolver(Conversacion c,Aprobacion a,bool approve,string reason,Guid? user,Guid? agent,CancellationToken ct)
    {
        Exigir(a.InvocacionHerramientaId is null, "Resuelve esta aprobacion mediante el motor de herramientas.");
        Exigir(!string.IsNullOrWhiteSpace(reason),"Explica la decision.");
        var target=approve?"APROBADA":"RECHAZADA";
        if(a.Estado!="PENDIENTE"){Exigir(a.Estado==target&&a.UsuarioAprobadorId==user&&a.AgenteAprobadorId==agent&&a.Motivo==reason,"La aprobacion ya tiene otra decision.");return;}
        CicloOrquestacion.ValidarRevision(a, await CargarCiclo(c, ct));
        var p=await Politica(c.PoliticaOrquestacionId,ct);
        Exigir(agent is null||!p.ExigirRevisorDistinto||a.AgenteSolicitanteId!=agent,"El productor no puede autoaprobarse.");
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Aprobaciones" SET "Estado"={target},"Motivo"={reason},"FechaDecision"={Ahora},"UsuarioAprobadorId"={user},"AgenteAprobadorId"={agent} WHERE "Id"={a.Id} AND "Estado"='PENDIENTE'""",ct);
        if(a.Accion=="ACEPTAR_TAREA"){
            Exigir(a.ArtefactoId.HasValue&&a.TareaId.HasValue,"Falta el entregable evaluado.");
            var state=approve?"ACEPTADA":"REQUIERE_CAMBIOS";
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Tareas" SET "Estado"={state},"FechaModificacion"={Ahora},"FechaFinalizacion"={(approve?(DateTimeOffset?)Ahora:null)} WHERE "Id"={a.TareaId}""",ct);
            if(approve)await HabilitarTareas(c,ct);
        }else if(a.Accion=="ACEPTAR_SOLICITUD"){
            Exigir(a.ArtefactoId.HasValue&&c.SolicitudId.HasValue,"Falta la entrega final.");
            if(approve)Exigir(!await db.Set<Tarea>().AnyAsync(t=>t.SolicitudId==c.SolicitudId&&t.Estado!="ACEPTADA",ct),"Quedan tareas sin aceptar.");
            var state=approve?"ACEPTADA":"EN_CURSO";
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Solicitudes" SET "Estado"={state},"FechaModificacion"={Ahora} WHERE "Id"={c.SolicitudId}""",ct);
            if(approve)await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Conversaciones" SET "Estado"='ACEPTADA',"FechaModificacion"={Ahora} WHERE "Id"={c.Id}""",ct);
        }
        await Mensaje(c,agent,user,a.AgenteSolicitanteId,null,a.TareaId,"APROBACION",JsonSerializer.Serialize(new{a.Id,a.Accion,decision=target,motivo=reason},Json),"decision:"+a.Id,ct);
        if(a.Accion is not ("ACEPTAR_TAREA" or "ACEPTAR_SOLICITUD")){
            var origin=await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x=>x.Id==a.EjecucionId,ct);
            await Programar(c,origin.AgenteId,origin.TareaId,origin.Tipo!,"autorizacion:"+a.Id,ct);
        }else if(c.SolicitudId.HasValue&&!(a.Accion=="ACEPTAR_SOLICITUD"&&approve)){
            await CoordinarTrasRevision(c, a, ct);
        }
    }
    public async Task Aprobar(Guid office,Guid user,Guid id,ResolverAprobacion decision,CancellationToken ct)
    {
        var a=await db.Set<Aprobacion>().AsNoTracking().SingleOrDefaultAsync(x=>x.Id==id&&x.OficinaId==office,ct)??throw new ResourceNotFoundException("Aprobacion no disponible.");
        var origin=await db.Set<Ejecucion>().AsNoTracking().SingleAsync(e=>e.Id==a.EjecucionId,ct);var c=await Propia(office,user,origin.ConversacionId!.Value,ct);
        await UsuarioActivo(office,user,ct);await using var tx=await db.Database.BeginTransactionAsync(ct);await Bloquear(c.Id,ct);
        c=await db.Set<Conversacion>().AsNoTracking().SingleAsync(x=>x.Id==c.Id,ct);Exigir(c.Estado=="ACTIVA"||c.Estado=="ACEPTADA","La conversacion esta pausada, bloqueada o cancelada.");
        a=await db.Set<Aprobacion>().AsNoTracking().SingleAsync(x=>x.Id==id,ct);Exigir(a.AgenteAprobadorId is null,"La aprobacion esta asignada a un agente.");
        await Resolver(c,a,decision.Aprobar,decision.Motivo,user,null,ct);
        if(c.SolicitudId.HasValue)await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Solicitudes" SET "Version"="Version"+1 WHERE "Id"={c.SolicitudId}""",ct);
        await tx.CommitAsync(ct);db.ChangeTracker.Clear();
    }
    public async Task Controlar(Guid office,Guid user,Guid id,string action,CancellationToken ct)
    {
        var c=await Propia(office,user,id,ct);await UsuarioActivo(office,user,ct);
        await using var tx=await db.Database.BeginTransactionAsync(ct);await Bloquear(c.Id,ct);db.ChangeTracker.Clear();c=await Propia(office,user,id,ct);
        if(action=="eliminar")
        {
            Exigir(c.Estado is "CANCELADA" or "ACEPTADA" or "BLOQUEADA", "Cancela la solicitud antes de eliminarla.");
            Exigir(!await db.Set<Ejecucion>().AnyAsync(e=>e.ConversacionId==c.Id&&(e.Estado=="EN_CURSO"||e.Estado=="PAUSA_SOLICITADA"||e.Estado=="PENDIENTE"||e.ArrendamientoHasta>Ahora),ct), "Espera a que termine la ejecuci\u00f3n en curso antes de eliminar la solicitud.");
            Exigir(!await db.Set<Ejecucion>().IgnoreQueryFilters().AnyAsync(e=>e.ConversacionId==c.Id&&e.Estado=="INCIERTA",ct), "La solicitud tiene una ejecucion sin confirmar. Resuelve su resultado antes de eliminarla.");
            Exigir(!await (from i in db.Set<Nagaira.Office.Features.InvocacionesHerramientas.Domain.InvocacionHerramienta>()
                join e in db.Set<Ejecucion>().IgnoreQueryFilters() on i.EjecucionId equals e.Id
                where e.ConversacionId==c.Id && (i.Estado=="EN_CURSO"||i.Estado=="INCIERTA"||i.EstadoReserva=="INCIERTA")
                select i.Id).AnyAsync(ct), "La solicitud tiene operaciones o costos sin confirmar. Resuelvelos antes de eliminarla; sus recursos siguen reservados.");
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Conversaciones" SET "Activo"=false,"FechaModificacion"={Ahora} WHERE "Id"={c.Id}""",ct);
            if(c.SolicitudId.HasValue)
                await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Solicitudes" SET "Activo"=false,"Version"="Version"+1,"FechaModificacion"={Ahora} WHERE "Id"={c.SolicitudId}""",ct);
            await tx.CommitAsync(ct);db.ChangeTracker.Clear();return;
        }
        Exigir(c.Estado!="ACEPTADA","La solicitud ya fue aceptada.");
        var executions=await db.Set<Ejecucion>().AsNoTracking().Where(e=>e.ConversacionId==c.Id).ToArrayAsync(ct);
        string status;
        if(action=="pausar"){
            Exigir(c.Estado is "ACTIVA" or "PAUSADA","No se puede pausar este estado.");status="PAUSADA";
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"=CASE WHEN "Estado"='EN_CURSO' THEN 'PAUSA_SOLICITADA' ELSE 'PAUSADA' END,"FechaHoraPausa"={Ahora} WHERE "ConversacionId"={c.Id} AND "Estado" IN ('PENDIENTE','EN_CURSO','ESPERANDO_APROBACION')""",ct);
        }else if(action=="reanudar"){
            Exigir(c.Estado is "PAUSADA" or "ACTIVA","Un resultado incierto o un bloqueo requiere resolucion; no se reenvian llamadas automaticamente.");status="ACTIVA";
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='PENDIENTE',"FechaHoraReanudacion"={Ahora} WHERE "ConversacionId"={c.Id} AND "Estado"='PAUSADA'""",ct);
        }else{
            Exigir(action=="cancelar","Accion desconocida.");status="CANCELADA";
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='CANCELADA' WHERE "ConversacionId"={c.Id} AND "Estado" IN ('PENDIENTE','EN_CURSO','PAUSADA','PAUSA_SOLICITADA','ESPERANDO_APROBACION')""",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Tareas" SET "Estado"='CANCELADA',"FechaModificacion"={Ahora} WHERE "SolicitudId"={c.SolicitudId} AND "Estado"<>'ACEPTADA'""",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Aprobaciones" SET "Estado"='CANCELADA',"FechaDecision"={Ahora} WHERE "EjecucionId" IN (SELECT "Id" FROM "Ejecuciones" WHERE "ConversacionId"={c.Id}) AND "Estado"='PENDIENTE'""",ct);
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Conversaciones" SET "Estado"={status},"FechaModificacion"={Ahora} WHERE "Id"={c.Id}""",ct);
        if(c.SolicitudId.HasValue){var state=status=="ACTIVA"?"EN_CURSO":status;await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Solicitudes" SET "Estado"={state},"Version"="Version"+1,"FechaModificacion"={Ahora} WHERE "Id"={c.SolicitudId}""",ct);}
        await SincronizarControl(c, action, ct);
        foreach(var e in executions.Where(e=>e.Estado is "PENDIENTE" or "EN_CURSO" or "PAUSADA"))await Evento(e,action=="pausar"&&e.Estado=="EN_CURSO"?"PAUSA_SOLICITADA":action.ToUpperInvariant(),"Control del usuario",ct);
        await tx.CommitAsync(ct);db.ChangeTracker.Clear();
    }
}
