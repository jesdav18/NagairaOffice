using Nagaira.Office.Features.Orquestacion.Domain.Services.Interfaces;
using Nagaira.Office.Features.AgentRuntime.Application;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository(OfficeDbContext db,
    IntegridadGrafoTareas grafos, IOptions<CatalogoOptions> acceso, TimeProvider reloj, RuntimeAgentes runtime, RegistroRecuperacion? recuperacion = null,
    ICicloOrquestacion? ciclo = null, IPlanificadorDelegacion? planificador = null, IContextoOperativo? contexto = null, IRecuperacionOperativa? reactivacion = null, ILecturaContexto? lectura = null,
    IOptions<RouterOptions>? opcionesRouter = null, ISeguimientoConversacion? seguimiento = null,
    IContinuidadComunicacion? comunicaciones = null, IContextoEntregables? entregables = null):IOrquestacionRepository, IProcesoOrquestacionRepository
{
    private readonly IContinuidadComunicacion continuidadComunicacion = comunicaciones ?? new ContinuidadComunicacion();
    private readonly IContextoEntregables contextoEntregables = entregables ?? new ContextoEntregables();
    private readonly ISeguimientoConversacion seguimientoConversacion = seguimiento ?? new SeguimientoConversacion();
    private readonly ILecturaContexto lecturaContexto = lectura
        ?? new LecturaContexto(new ContadorTokens(), contexto ?? new ContextoOperativo(new ContadorTokens()));
    private readonly IRecuperacionOperativa recuperacionOperativa = reactivacion ?? new RecuperacionOperativa();
    private readonly IContextoOperativo contextoOperativo = contexto ?? new ContextoOperativo(new ContadorTokens());
    private readonly IPlanificadorDelegacion planes = planificador ?? new PlanificadorDelegacion();
    private readonly ICicloOrquestacion cicloOrquestacion = ciclo ?? new CicloOrquestacion();

    private DateTimeOffset Ahora => reloj.GetUtcNow();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static void Exigir(bool condition,string text)=>ReglasRegistro.Requerir(condition,text);
    private Task Bloquear(Guid id,CancellationToken ct)=>db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"orquestacion:"+id},0))",ct);
    private async Task<Agente> AgenteActivo(Guid office,Guid id,CancellationToken ct)=>await db.Set<Agente>().AsNoTracking().SingleOrDefaultAsync(a=>a.OficinaId==office&&a.Id==id,ct)??throw new DomainValidationException("Agente no disponible en esta oficina.");
    private async Task Permiso(Guid office,Guid id,string codigo,CancellationToken ct)
    {
        await AgenteActivo(office,id,ct);
        Exigir(await (from ap in db.Set<AgentePermiso>() join p in db.Set<Permiso>() on ap.PermisoId equals p.Id where ap.AgenteId==id&&ap.NivelAutorizacion=="PERMITIDO"&&ap.Activo&&ap.HerramientaId==null&&ap.RecursoId==null&&ap.EntornoId==null&&(ap.VigenteDesde==null||ap.VigenteDesde<=DateTimeOffset.UtcNow)&&(ap.VigenteHasta==null||ap.VigenteHasta>DateTimeOffset.UtcNow)&&p.Codigo==codigo select p.Id).AnyAsync(ct),"El agente no tiene permiso: "+codigo);
    }
    private async Task UsuarioActivo(Guid office,Guid user,CancellationToken ct)
    {
        var roles=acceso.Value.RolesEdicion;
        Exigir(await db.Database.SqlQuery<bool>($"""SELECT EXISTS(SELECT 1 FROM "Usuarios" u JOIN "UsuariosCredenciales" c ON c."UsuarioId"=u."Id" JOIN "Oficinas" o ON o."Id"={office} WHERE u."Id"={user} AND u."Activo" AND o."Activo" AND (c."Rol"='ADMIN' OR EXISTS(SELECT 1 FROM "OficinasUsuarios" m WHERE m."UsuarioId"=u."Id" AND m."OficinaId"=o."Id" AND m."Activo" AND m."Rol"=ANY({roles})))) AS "Value" """).SingleAsync(ct),"El usuario no tiene permiso vigente en la oficina.");
    }
    private async Task<Conversacion> Propia(Guid office,Guid user,Guid id,CancellationToken ct)=>await db.Set<Conversacion>().SingleOrDefaultAsync(c=>c.OficinaId==office&&c.UsuarioCreadorId==user&&(c.SolicitudId==id||c.Id==id),ct)??throw new ResourceNotFoundException("Solicitud o conversacion no disponible.");
    private async Task<PoliticaOrquestacion> Politica(Guid? id,CancellationToken ct)=>await db.Set<PoliticaOrquestacion>().AsNoTracking().SingleOrDefaultAsync(p=>p.Id==id,ct)??throw new DomainValidationException("Configura una politica de orquestacion.");

    public async Task<object> Configuracion(Guid office,CancellationToken ct)
    {
        var o=await db.Oficinas.AsNoTracking().SingleAsync(x=>x.Id==office,ct);
        return new { coordinadorId=o.AgenteOrquestadorId,politica=o.PoliticaOrquestacionId.HasValue?await Politica(o.PoliticaOrquestacionId,ct):null,
            permisos=await (from ap in db.Set<AgentePermiso>() join permission in db.Set<Permiso>() on ap.PermisoId equals permission.Id join agent in db.Set<Agente>() on ap.AgenteId equals agent.Id where agent.OficinaId==office&&ap.NivelAutorizacion=="PERMITIDO"&&ap.Activo&&ap.HerramientaId==null&&ap.RecursoId==null&&ap.EntornoId==null&&(ap.VigenteDesde==null||ap.VigenteDesde<=DateTimeOffset.UtcNow)&&(ap.VigenteHasta==null||ap.VigenteHasta>DateTimeOffset.UtcNow) select new{ap.AgenteId,permission.Codigo}).ToArrayAsync(ct),
            agentes=await db.Set<Agente>().Where(a=>a.OficinaId==office).Select(a=>new{a.Id,a.Nombre,a.Descripcion}).ToArrayAsync(ct) };
    }
    private static readonly string[] CodigosPermiso=["ORQUESTAR","EJECUTAR_TAREA","COMUNICAR","REVISAR","ACEPTAR","SOLICITAR_APROBACION"];
    public async Task Permisos(Guid office,Guid agent,string[] codes,CancellationToken ct)
    {
        Exigir(codes is not null&&codes.All(CodigosPermiso.Contains),"Permisos desconocidos.");await AgenteActivo(office,agent,ct);
        await using var tx=await db.Database.BeginTransactionAsync(ct);await Bloquear(Guid.Empty,ct);
        foreach(var code in CodigosPermiso){
            var p=await db.Set<Permiso>().SingleOrDefaultAsync(x=>x.Codigo==code,ct);
            if(p is null){p=Nagaira.Office.Features.Permisos.Domain.Entities.Permiso.Crear(new(code,code,null),Ahora);db.Add(p);await db.SaveChangesAsync(ct);}
            var existing=await db.Set<AgentePermiso>().SingleOrDefaultAsync(x=>x.Activo&&x.AgenteId==agent&&x.PermisoId==p.Id&&x.HerramientaId==null&&x.RecursoId==null&&x.EntornoId==null,ct);
            var data=new AgentePermisoDatos(agent,p.Id,codes!.Contains(code) ? "PERMITIDO" : "PROHIBIDO");
            if(existing is null)
            {
                var permiso = AgentePermiso.Crear(data, Ahora);
                permiso.AsignarOficina(office);
                db.Add(permiso);
            }
            else existing.Actualizar(data,Ahora);
        }
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);db.ChangeTracker.Clear();
    }
    public async Task Configurar(Guid office,ConfigurarOrquestacion datos,CancellationToken ct)
    {
        datos.Politica.Validar(); await Permiso(office,datos.CoordinadorId,"ORQUESTAR",ct);
        await using var tx=await db.Database.BeginTransactionAsync(ct);await Bloquear(office,ct);
        var p=datos.Politica; p.Id=Guid.NewGuid();p.Version=1+(await db.Set<PoliticaOrquestacion>().Where(x=>x.Codigo==p.Codigo).MaxAsync(x=>(int?)x.Version,ct)??0);p.FechaCreacion=Ahora;p.Activo=true;
        db.Add(p);await db.SaveChangesAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Oficinas" SET "PoliticaOrquestacionId"={p.Id},"AgenteOrquestadorId"={datos.CoordinadorId},"FechaModificacion"={Ahora} WHERE "Id"={office}""",ct);
        await tx.CommitAsync(ct);db.ChangeTracker.Clear();
    }
    public async Task<object> Crear(Guid office,Guid user,CrearSolicitud datos,CancellationToken ct)
    {
        Exigir(datos.Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(datos.Objetivo)&&datos.Objetivo.Length<=12000,"Objetivo invalido (maximo 12000 caracteres).");
        await UsuarioActivo(office,user,ct);
        await using var tx=await db.Database.BeginTransactionAsync(ct);await Bloquear(datos.Id,ct);
        var exists=await db.Set<Solicitud>().IgnoreQueryFilters().SingleOrDefaultAsync(x=>x.Id==datos.Id,ct);
        if(exists is not null){Exigir(exists.OficinaId==office&&exists.UsuarioSolicitanteId==user&&exists.Descripcion==datos.Objetivo,"Identificador utilizado por otra solicitud.");return new{exists.Id,exists.Estado};}
        var o=await db.Oficinas.AsNoTracking().SingleAsync(x=>x.Id==office,ct);var p=await Politica(o.PoliticaOrquestacionId,ct);Exigir(p.Activo,"Politica inactiva.");
        Exigir(o.AgenteOrquestadorId.HasValue,"Selecciona un coordinador.");await Permiso(office,o.AgenteOrquestadorId!.Value,"ORQUESTAR",ct);
        var s=Solicitud.Crear(new(office,o.AgenteOrquestadorId,datos.Objetivo[..Math.Min(160,datos.Objetivo.Length)],datos.Objetivo,"EN_CURSO"),Ahora);s.Identificar(datos.Id);s.ConfigurarOrquestacion(user,p.Id,0);db.Add(s);await db.SaveChangesAsync(ct);
        var c=Conversacion.Crear(new(office,s.Id,"ACTIVA"),Ahora);c.Identificar(s.Id);c.ConfigurarOrquestacion(user,p.Id);db.Add(c);await db.SaveChangesAsync(ct);
        await Incorporar(c,o.AgenteOrquestadorId.Value,"Coordinar la solicitud",null,ct);
        await Mensaje(c,null,user,null,null,null,"OBJETIVO",datos.Objetivo,"objetivo",ct);
        await Programar(c,o.AgenteOrquestadorId.Value,null,"COORDINACION","inicio",ct);
        await tx.CommitAsync(ct);db.ChangeTracker.Clear();return new{s.Id,s.Estado};
    }
    public async Task<object> Directo(Guid office,Guid user,EnviarDirecto datos,CancellationToken ct)
    {
        Exigir(datos.Id!=Guid.Empty&&!string.IsNullOrWhiteSpace(datos.Texto)&&datos.Texto.Length<=12000,"Mensaje invalido.");await UsuarioActivo(office,user,ct);
        await using var tx=await db.Database.BeginTransactionAsync(ct);await Bloquear(datos.Id,ct);
        if(await db.Set<Conversacion>().AnyAsync(c=>c.Id==datos.Id,ct)){
            var old=await Propia(office,user,datos.Id,ct);var initial=await db.Set<Mensaje>().SingleAsync(m=>m.ConversacionId==old.Id&&m.ClaveOperacion=="objetivo",ct);
            Exigir(initial.Contenido==datos.Texto&&initial.AgenteDestinatarioId==datos.AgenteId,"Identificador usado con otro mensaje.");return new{old.Id};
        }
        await Permiso(office,datos.AgenteId,"COMUNICAR",ct);
        var o=await db.Oficinas.AsNoTracking().SingleAsync(x=>x.Id==office,ct);var p=await Politica(o.PoliticaOrquestacionId,ct);Exigir(p.Activo,"Politica inactiva.");
        var c=Conversacion.Crear(new(office,null,"ACTIVA"),Ahora);c.Identificar(datos.Id);c.ConfigurarOrquestacion(user,p.Id);db.Add(c);await db.SaveChangesAsync(ct);
        await Incorporar(c,datos.AgenteId,"Conversacion directa",null,ct);
        await Mensaje(c,null,user,datos.AgenteId,null,null,"DIRECTO",datos.Texto,"objetivo",ct);
        await Programar(c,datos.AgenteId,null,"MENSAJE","inicio",ct);
        await tx.CommitAsync(ct);db.ChangeTracker.Clear();return new{c.Id};
    }
    public async Task<object> Listar(Guid office,Guid user,CancellationToken ct)=>await db.Set<Conversacion>().Where(c=>c.OficinaId==office&&c.UsuarioCreadorId==user&&c.PoliticaOrquestacionId!=null).OrderByDescending(c=>c.FechaCreacion).Select(c=>new{c.Id,c.SolicitudId,c.Estado,c.FechaCreacion,Objetivo=db.Set<Mensaje>().Where(m=>m.ConversacionId==c.Id&&m.ClaveOperacion=="objetivo").Select(m=>m.Contenido).FirstOrDefault()}).Take(100).ToArrayAsync(ct);
    public async Task<object> Detalle(Guid office,Guid user,Guid id,CancellationToken ct)
    {
        var c=await Propia(office,user,id,ct);
        var cicloActual = await CargarCiclo(c, ct);
        var esperas = cicloActual.Ejecuciones.Where(x => x.Estado == "PENDIENTE")
            .Select(x => new { ejecucionId = x.Id, evaluacion = cicloOrquestacion.EvaluarIntervencion(cicloActual, x) })
            .Where(x => x.evaluacion.Disposicion is not (DisposicionIntervencion.Ejecutar or DisposicionIntervencion.Descartar))
            .Select(x => new { x.ejecucionId, x.evaluacion.Codigo, x.evaluacion.Motivo }).ToArray();
        return new { conversacion=c,esperas,contratosFinalizacion=cicloActual.Contratos,solicitud=c.SolicitudId.HasValue?await db.Set<Solicitud>().SingleAsync(s=>s.Id==c.SolicitudId,ct):null,
            participantes=await db.Set<ConversacionParticipante>().Where(x=>x.ConversacionId==c.Id).ToArrayAsync(ct),
            tareas=await db.Set<Tarea>().Where(t=>c.SolicitudId!=null&&t.SolicitudId==c.SolicitudId).ToArrayAsync(ct),
            ejecuciones=await db.Set<Ejecucion>().Where(e=>e.ConversacionId==c.Id).OrderBy(e=>e.FechaHoraInicio).ToArrayAsync(ct),
            llamadasModelo=await (from l in db.Set<LlamadaModelo>().AsNoTracking()
                join e in db.Set<Ejecucion>() on l.EjecucionId equals e.Id
                join m in db.Set<Nagaira.Office.Features.Modelos.Domain.Entities.Modelo>() on l.ModeloId equals m.Id
                where e.ConversacionId==c.Id && l.OficinaId==office
                orderby l.FechaHoraInicio
                select new { l.Id,l.EjecucionId,modelo=m.Identificador,l.Estado,l.ErrorCodigo,l.TokensEntrada,l.TokensSalida,
                    l.CostoTotal,l.Moneda,l.CostoReservado,l.EstadoReserva,l.FechaHoraInicio,l.FechaHoraFin,
                    l.NumeroIntento,l.ClaveOperacion,l.IdentificadorProveedor,l.ProveedorCredencialId }).ToArrayAsync(ct),
            accionesHerramientas=await (from i in db.Set<Nagaira.Office.Features.InvocacionesHerramientas.Domain.InvocacionHerramienta>()
                join e in db.Set<Ejecucion>() on i.EjecucionId equals e.Id
                join a in db.Set<Nagaira.Office.Features.AccionesHerramientas.Domain.AccionHerramienta>() on i.AccionHerramientaId equals a.Id
                where e.ConversacionId==c.Id && i.OficinaId==office select new { a.Id,a.Nombre }).Distinct().ToArrayAsync(ct),
            invocaciones=await db.Set<Nagaira.Office.Features.InvocacionesHerramientas.Domain.InvocacionHerramienta>()
                .Where(i => i.OficinaId == office && db.Set<Ejecucion>().Any(e => e.Id == i.EjecucionId && e.ConversacionId == c.Id))
                .OrderBy(i => i.FechaCreacion).ToArrayAsync(ct),
            activaciones = await db.Set<ActivacionAgente>().Where(x => x.ConversacionId == c.Id)
                .OrderBy(x => x.FechaCreacion).ToArrayAsync(ct),
            decisiones = await db.Set<DecisionEstado>().Where(x => x.ConversacionId == c.Id)
                .OrderBy(x => x.FechaCreacion)
                .Select(x => new { x.Id, x.EjecucionId, x.MensajeRespuestaId, x.Estado,
                    x.Motivo, x.FechaCreacion, x.FechaConfirmacion }).ToArrayAsync(ct),
            sesiones = await db.Set<Nagaira.Office.Features.AgentRuntime.Domain.SesionAgente>()
                .Where(x => x.ConversacionId == c.Id).OrderBy(x => x.FechaCreacion).ToArrayAsync(ct),
            dependencias = cicloActual.Dependencias,
            entradas = await db.Set<Mensaje>().AsNoTracking()
                .Where(x => x.ConversacionId == c.Id && x.Tipo == "ENTRADA")
                .OrderBy(x => x.Secuencia)
                .Select(x => new { x.Id, x.EjecucionId, x.ClaveOperacion, x.Contenido, x.FechaEnvio })
                .ToArrayAsync(ct),
            eventos = await (from evento in db.Set<EventoEjecucion>()
                join ejecucion in db.Set<Ejecucion>() on evento.EjecucionId equals ejecucion.Id
                where ejecucion.ConversacionId == c.Id
                orderby evento.FechaEvento
                select evento).AsNoTracking().ToArrayAsync(ct),
            mensajes=await db.Set<Mensaje>().Where(m=>m.ConversacionId==c.Id&&m.Tipo!="ENTRADA").OrderBy(m=>m.Secuencia).ToArrayAsync(ct),
            aprobaciones=await db.Set<Aprobacion>().Where(a=>db.Set<Ejecucion>().Any(e=>e.Id==a.EjecucionId&&e.ConversacionId==c.Id)).ToArrayAsync(ct),
            artefactos = await db.Set<Artefacto>().AsNoTracking()
                .Where(a => a.OficinaId == office && !a.Nombre.StartsWith("archivo-contexto:")
                    && (c.SolicitudId != null && a.SolicitudId == c.SolicitudId
                        || db.Set<Ejecucion>().Any(e => e.Id == a.EjecucionId && e.ConversacionId == c.Id)))
                .ToArrayAsync(ct)
        };
    }
    private async Task Incorporar(Conversacion c,Guid agent,string funcion,Guid? decision,CancellationToken ct)
    {
        var a=await AgenteActivo(c.OficinaId,agent,ct);
        if(c.SolicitudId.HasValue&&!await db.Set<SolicitudAgente>().AnyAsync(x=>x.SolicitudId==c.SolicitudId&&x.AgenteId==agent,ct))db.Add(new SolicitudAgente{SolicitudId=c.SolicitudId.Value,AgenteId=agent,Funcion=funcion,NombreAlInicio=a.Nombre,InstruccionesAlInicio=a.Instrucciones,FechaIncorporacion=Ahora,MensajeIncorporacionId=decision});
        if(!await db.Set<ConversacionParticipante>().IgnoreQueryFilters().AnyAsync(x=>x.ConversacionId==c.Id&&x.AgenteId==agent,ct))db.Add(ConversacionParticipante.Crear(new(c.OficinaId,c.Id,agent),Ahora));
        await db.SaveChangesAsync(ct);
    }
    private async Task<Mensaje> Mensaje(Conversacion c,Guid? agent,Guid? user,Guid? recipient,Guid? execution,Guid? task,string type,string content,string key,CancellationToken ct)
    {
        var existing=await db.Set<Mensaje>().SingleOrDefaultAsync(m=>m.ConversacionId==c.Id&&m.ClaveOperacion==key,ct);if(existing is not null)return existing;
        var sequence=1+(await db.Set<Mensaje>().Where(m=>m.ConversacionId==c.Id).MaxAsync(m=>m.Secuencia,ct)??0);
        var m=Nagaira.Office.Features.Mensajes.Domain.Entities.Mensaje.Crear(new(c.Id,agent,content),Ahora);
        m.ConfigurarOrquestacion(type,user,recipient,execution,task,sequence,key);db.Add(m);await db.SaveChangesAsync(ct);return m;
    }
    private async Task<Ejecucion> Programar(Conversacion c,Guid agent,Guid? task,string type,string key,CancellationToken ct)
    {
        var activacion = await db.Set<ActivacionAgente>().AsNoTracking()
            .SingleOrDefaultAsync(x => x.ConversacionId == c.Id && x.ClaveOperacion == key, ct);
        if (activacion is not null)
        {
            activacion.ValidarDestino(agent, task, type);
            return await db.Set<Ejecucion>().SingleAsync(x => x.Id == activacion.EjecucionId, ct);
        }

        var old = await db.Set<Ejecucion>()
            .SingleOrDefaultAsync(e => e.ConversacionId == c.Id && e.ClaveOperacion == key, ct);
        if (old is not null)
        {
            Exigir(old.AgenteId == agent && old.TareaId == task && old.Tipo == type,
                "La clave de operacion pertenece a otro trabajo.");
            await RegistrarActivacion(c, old, key, ct);
            return old;
        }
        Exigir(c.Estado == "ACTIVA", "La conversacion no admite nuevas intervenciones.");
        if (type == "COORDINACION")
        {
            var pendiente = await db.Set<Ejecucion>().OrderBy(x => x.FechaHoraInicio).FirstOrDefaultAsync(x =>
                x.ConversacionId == c.Id && x.AgenteId == agent && x.Tipo == type
                && x.Estado == "PENDIENTE" && x.CheckpointReferencia == null, ct);
            if (pendiente is not null)
            {
                await RegistrarActivacion(c, pendiente, key, ct);
                return pendiente;
            }
        }

        if (type == "TAREA")
        {
            var pendiente = await db.Set<Ejecucion>().FirstOrDefaultAsync(x =>
                x.ConversacionId == c.Id && x.TareaId == task && x.Tipo == type
                && x.Estado == "PENDIENTE", ct);
            if (pendiente is not null)
            {
                await RegistrarActivacion(c, pendiente, key, ct);
                return pendiente;
            }
        }

        var e=Ejecucion.Crear(new(c.OficinaId,agent,task,"PENDIENTE",null,null,null),Ahora);
        e.ConfigurarOrquestacion(c.SolicitudId, c.Id, type, key, null, null, null);
        db.Add(e);
        await db.SaveChangesAsync(ct);
        await RegistrarActivacion(c, e, key, ct);
        return e;
    }
    private async Task RegistrarActivacion(Conversacion conversacion, Ejecucion ejecucion,
        string clave, CancellationToken ct)
    {
        db.Add(ActivacionAgente.Crear(conversacion.OficinaId, conversacion.Id,
            ejecucion.AgenteId, conversacion.SolicitudId, ejecucion.TareaId,
            ejecucion.Id, clave, ejecucion.Tipo!, Ahora));
        await db.SaveChangesAsync(ct);
    }

    private async Task Evento(Ejecucion e,string type,string detail,CancellationToken ct){db.Add(EventoEjecucion.Crear(new(e.Id,type,detail),Ahora));await db.SaveChangesAsync(ct);}
}
