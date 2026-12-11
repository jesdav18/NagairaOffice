using System.Text.Json;
using Nagaira.Office.Features.Ambiente.Application;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class ComportamientoController(OfficeDbContext db, IAccesoCatalogo acceso, IConfiguracionRuntimeAmbientalService runtime) : ControllerBase
{
    private static readonly string[] ProfileColumns = ["Nombre","EstrategiaSeleccion","PriorizarTrabajo","RegresarAlPuesto","AsignarPuestoAutomaticamente","VolverAlOrigen","PausaEntreActividadesSegundos","EsperaLugarSegundos","MargenActividadSegundos","LimiteSalidaSegundos","ReintentoTrabajoSegundos","MaximoCandidatos","PermitirPaseos","IntentosPaseo","AlcancePaseo","PasoMuestreoPaseo","EsperaPaseoSegundos"];
    public sealed record Selection(Guid? RevisionId);
    private async Task<Guid> Revision(Guid office, CancellationToken ct) => (await db.Database.SqlQuery<Selection>($"""SELECT a."RevisionActualId" AS "RevisionId" FROM "Oficinas" o LEFT JOIN "OficinasApariencias" a ON a."Id"=o."AparienciaSeleccionadaId" WHERE o."Id"={office}""").SingleAsync(ct)).RevisionId ?? throw new DomainValidationException("Guarda primero el diseÃ±o de esta oficina.");
    private static void Require(bool ok,string message){if(!ok)throw new DomainValidationException(message);}
    private async Task ProfileAccess(Guid office,Guid profile,CancellationToken ct){Require(await db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM "PerfilesComportamiento" WHERE "Id"={profile} AND ("OficinaId" IS NULL OR "OficinaId"={office})""").SingleAsync(ct)==1,"Perfil no disponible en esta oficina.");}
    [HttpGet("{oficina:guid}")]
    public async Task<JsonElement> Get(Guid oficina,CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina,false,ct);
        var json=await db.Database.SqlQuery<string>($"""
        SELECT jsonb_build_object(
         'revisionId',a."RevisionActualId",'environment',to_jsonb(c),
         'profiles',(SELECT COALESCE(jsonb_agg(politica_ambiental(p."Id") ORDER BY p."Nombre"),'[]') FROM "PerfilesComportamiento" p WHERE p."OficinaId" IS NULL OR p."OficinaId"={oficina}),
         'routines',(SELECT COALESCE(jsonb_agg(to_jsonb(r) ORDER BY r."Nombre"),'[]') FROM "RutinasPersonajes" r WHERE r."Activa"),
         'characters',(SELECT COALESCE(jsonb_agg(to_jsonb(p)||jsonb_build_object('Nombre',i."Nombre",'Clips',(SELECT value->'clips' FROM jsonb_array_elements(rv."DocumentoJson"::jsonb->'resources') WHERE COALESCE(value->>'catalogVersionId',value->>'id')=i."VersionRecursoId"::text LIMIT 1)) ORDER BY i."Nombre"),'[]') FROM "ConfiguracionPersonajesOficina" p JOIN "InstanciasDiseno" i ON i."RevisionId"=p."RevisionId" AND i."InstanciaId"=p."InstanciaPersonajeId" WHERE p."RevisionId"=a."RevisionActualId"),
         'instances',(SELECT COALESCE(jsonb_agg(to_jsonb(i) ORDER BY i."Nombre"),'[]') FROM "InstanciasDiseno" i WHERE i."RevisionId"=a."RevisionActualId" AND i."Tipo"<>'PERSONAJE'),
         'assignments',(SELECT COALESCE(jsonb_agg(to_jsonb(x)||jsonb_build_object('Nombre',r."Nombre",'Mueble',i."Nombre",'NumeroVersion',v."NumeroVersion",'Point',jsonb_build_array(pt."X",pt."Y",pt."Z"),'Orientation',pt."Orientacion",'Steps',(SELECT jsonb_agg(to_jsonb(s) ORDER BY s."Orden") FROM "PasosRutinasPersonajes" s WHERE s."VersionRutinaId"=v."Id"),'Targets',(SELECT jsonb_agg(to_jsonb(d) ORDER BY d."RolDestino") FROM "DestinosRutinasInstancias" d WHERE d."RutinaInstanciaId"=x."Id")) ORDER BY i."Nombre",r."Nombre"),'[]') FROM "RutinasInstanciasOficina" x JOIN "VersionesRutinasPersonajes" v ON v."Id"=x."VersionRutinaId" JOIN "RutinasPersonajes" r ON r."Id"=v."RutinaId" JOIN "InstanciasDiseno" i ON i."RevisionId"=x."RevisionId" AND i."InstanciaId"=x."InstanciaMuebleId" JOIN "PuntosInteraccionRecursos" pt ON pt."VersionRecursoId"=i."VersionRecursoId" AND pt."Codigo"='entrada_'||v."Id"::text WHERE x."RevisionId"=a."RevisionActualId")
        )::text AS "Value"
        FROM "Oficinas" o JOIN "ConfiguracionAmbienteOficina" c ON c."OficinaId"=o."Id" LEFT JOIN "OficinasApariencias" a ON a."Id"=o."AparienciaSeleccionadaId" LEFT JOIN "RevisionesApariencia" rv ON rv."Id"=a."RevisionActualId" WHERE o."Id"={oficina}
        """).SingleAsync(ct);
        return JsonSerializer.Deserialize<JsonElement>(json);
    }
    [HttpGet("{oficina:guid}/document")]
    public async Task<object> Document(Guid oficina,CancellationToken ct) {
        await acceso.ExigirAsync(oficina,false,ct);var revision=await Revision(oficina,ct);
        var json=await db.Database.SqlQuery<string>($"""SELECT documento_ambiental({revision}) AS "Value" """).SingleAsync(ct);
        return new {revisionId=revision, document=JsonSerializer.Deserialize<JsonElement>(json).GetProperty("document")};
    }
    [HttpPost("{oficina:guid}/{section}")]
    public async Task<IActionResult> Save(Guid oficina,string section,JsonElement body,CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina,true,ct);
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        await db.Database.SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "Oficinas" WHERE "Id"={oficina} FOR UPDATE""").ToArrayAsync(ct);
        try {
            Guid? profileId=null;
            switch(section) {
                case "profile": profileId=await SaveProfile(oficina,body,ct);break;
                case "environment": await SaveEnvironment(oficina,body,ct);break;
                case "character": case "routine": case "interaction":
                    var revision=await Revision(oficina,ct);
                    Require(body.GetProperty("revisionId").GetGuid()==revision,"El diseÃ±o cambiÃ³. Actualiza la pantalla antes de guardar.");
                    if(section=="character")await SaveCharacter(oficina,revision,body,ct);
                    else await SaveRoutine(revision,body,section=="interaction",ct);
                    break;
                default: throw new DomainValidationException("SecciÃ³n no vÃ¡lida.");
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM "ReservasInteraccion" WHERE "SesionId" IN (SELECT "Id" FROM "SesionesAmbientales" WHERE "OficinaId"={oficina} AND "Estado"='ACTIVA')""",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "SesionesAmbientales" SET "Estado"='DETENIDA' WHERE "OficinaId"={oficina} AND "Estado"='ACTIVA'""",ct);
            await tx.CommitAsync(ct);return Ok(new {profileId});
        } catch(Npgsql.PostgresException e) when(e.SqlState is "23514" or "23502" or "23503" or "22P02" or "22003" or "23505") {throw new DomainValidationException("Revisa los valores y referencias del formulario.");}
    }
    private async Task<Guid> SaveProfile(Guid office,JsonElement body,CancellationToken ct)
    {
        var p=body.GetProperty("profile");var old=p.GetProperty("Id").GetGuid();await ProfileAccess(office,old,ct);
        Require(p.GetProperty("Nombre").GetString()?.Trim().Length is >0 and <=100,"Escribe un nombre de hasta 100 caracteres.");
        foreach(var key in ProfileColumns)Require(p.TryGetProperty(key,out _),"Falta el campo "+key);
        var owner=await db.Database.SqlQuery<bool>($"""SELECT ("OficinaId"={office}) IS TRUE AS "Value" FROM "PerfilesComportamiento" WHERE "Id"={old}""").SingleAsync(ct);
        var copy=body.TryGetProperty("copy",out var flag)&&flag.GetBoolean();var id=owner&&!copy?old:Guid.NewGuid();
        var fields=ProfileColumns.ToDictionary(k=>k,k=>p.GetProperty(k));
        var json=JsonSerializer.Serialize(fields);var cols=string.Join(",",ProfileColumns.Select(k=>'"'+k+'"'));
        var updates=string.Join(",",ProfileColumns.Select(k=>$"\"{k}\"=EXCLUDED.\"{k}\""));
        // Column identifiers come exclusively from the server whitelist, all values are parameters.
        var sql=$"INSERT INTO \"PerfilesComportamiento\" (\"Id\",\"OficinaId\",{cols}) SELECT @id,@office,{cols} FROM jsonb_populate_record(NULL::\"PerfilesComportamiento\",@json::jsonb) ON CONFLICT (\"Id\") DO UPDATE SET {updates}";
        await db.Database.ExecuteSqlRawAsync(sql,[new Npgsql.NpgsqlParameter("id",id),new Npgsql.NpgsqlParameter("office",office),new Npgsql.NpgsqlParameter("json",json)],ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM "ActividadesPerfilComportamiento" WHERE "PerfilId"={id}; DELETE FROM "ReaccionesPerfilComportamiento" WHERE "PerfilId"={id}""",ct);
        foreach(var a in body.GetProperty("activities").EnumerateArray()) {
            var routine=a.GetProperty("RutinaId").GetGuid();var priority=a.GetProperty("Prioridad").GetInt32();var weight=a.GetProperty("PesoSeleccion").GetDouble();var enabled=a.GetProperty("Habilitada").GetBoolean();
            Require(double.IsFinite(weight),"El peso debe ser un nÃºmero finito.");
            await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "ActividadesPerfilComportamiento" VALUES({id},{routine},{priority},{weight},{enabled})""",ct);
        }
        foreach(var r in body.GetProperty("reactions").EnumerateArray()) {
            var evt=r.GetProperty("Evento").GetString()!;var clip=r.GetProperty("Animacion").GetString()!;var duration=r.GetProperty("DuracionSegundos").GetDouble();
            Require(evt.Length is >0 and <=60&&clip.Length is >0 and <=100&&double.IsFinite(duration),"ReacciÃ³n no vÃ¡lida.");
            await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "ReaccionesPerfilComportamiento" VALUES({id},{evt},{clip},{duration})""",ct);
        }
        if(id!=old&&!copy) {
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "ConfiguracionAmbienteOficina" SET "PerfilPredeterminadoId"={id} WHERE "OficinaId"={office} AND "PerfilPredeterminadoId"={old}""",ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "ConfiguracionPersonajesOficina" c SET "PerfilId"={id} FROM "RevisionesApariencia" r JOIN "OficinasApariencias" a ON a."Id"=r."AparienciaId" WHERE c."RevisionId"=r."Id" AND a."OficinaId"={office} AND c."PerfilId"={old}""",ct);
        }
        return id;
    }
    private async Task SaveEnvironment(Guid office,JsonElement b,CancellationToken ct)
    {
        bool? labels=b.TryGetProperty("MostrarEtiquetasPersonajes",out var showLabels)?showLabels.GetBoolean():null;
        var profile=b.GetProperty("PerfilPredeterminadoId").GetGuid();await ProfileAccess(office,profile,ct);
        var max=b.GetProperty("MaximoPersonajes").GetInt32();var reserve=b.GetProperty("ReservaSegundos").GetDouble();var disconnect=b.GetProperty("DesconexionSegundos").GetDouble();
        Require(double.IsFinite(reserve)&&double.IsFinite(disconnect),"Los tiempos deben ser nÃºmeros finitos.");
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "ConfiguracionAmbienteOficina" SET "MostrarEtiquetasPersonajes"=COALESCE({labels},"MostrarEtiquetasPersonajes"),"PerfilPredeterminadoId"={profile},"MaximoPersonajes"={max},"ReservaSegundos"={reserve},"DesconexionSegundos"={disconnect} WHERE "OficinaId"={office}""",ct);
    }
    private async Task SaveCharacter(Guid office,Guid revision,JsonElement b,CancellationToken ct)
    {
        var id=b.GetProperty("InstanciaPersonajeId").GetGuid();Guid? profile=b.GetProperty("PerfilId").ValueKind==JsonValueKind.Null?null:b.GetProperty("PerfilId").GetGuid();if(profile.HasValue)await ProfileAccess(office,profile.Value,ct);
        var speed=b.GetProperty("Velocidad").GetDouble();var radius=b.GetProperty("Radio").GetDouble();var autonomous=b.GetProperty("Autonomo").GetBoolean();
        Require(double.IsFinite(speed)&&speed is >=.1 and <=5&&double.IsFinite(radius)&&radius is >=.05 and <=2,"Velocidad o radio fuera de rango.");
        Require(await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "ConfiguracionPersonajesOficina" SET "PerfilId"={profile},"Velocidad"={speed},"Radio"={radius},"Autonomo"={autonomous} WHERE "RevisionId"={revision} AND "InstanciaPersonajeId"={id}""",ct)==1,"Personaje no disponible.");
    }
    public sealed record Assignment(Guid Id,Guid VersionRutinaId,Guid InstanciaMuebleId,Guid RutinaId,Guid VersionRecursoId,string Metadatos);
    private async Task SaveRoutine(Guid revision,JsonElement b,bool interaction,CancellationToken ct)
    {
        var id=b.GetProperty("assignmentId").GetGuid();
        var a=await db.Database.SqlQuery<Assignment>($"""SELECT x."Id",x."VersionRutinaId",x."InstanciaMuebleId",v."RutinaId",i."VersionRecursoId",v."Metadatos"::text AS "Metadatos" FROM "RutinasInstanciasOficina" x JOIN "VersionesRutinasPersonajes" v ON v."Id"=x."VersionRutinaId" JOIN "InstanciasDiseno" i ON i."RevisionId"=x."RevisionId" AND i."InstanciaId"=x."InstanciaMuebleId" WHERE x."Id"={id} AND x."RevisionId"={revision}""").SingleOrDefaultAsync(ct)??throw new DomainValidationException("InteracciÃ³n no disponible.");
        Require(b.GetProperty("versionId").GetGuid()==a.VersionRutinaId,"La rutina cambiÃ³. Actualiza antes de guardar.");
        await db.Database.SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "RutinasPersonajes" WHERE "Id"={a.RutinaId} FOR UPDATE""").ToArrayAsync(ct);
        var next=Guid.NewGuid();var hash=Guid.NewGuid().ToString("N");
        await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "VersionesRutinasPersonajes" SELECT {next},{a.RutinaId},COALESCE(MAX("NumeroVersion"),0)+1,'PUBLICADA',{a.Metadatos}::jsonb,{hash} FROM "VersionesRutinasPersonajes" WHERE "RutinaId"={a.RutinaId}""",ct);
        var code="entrada_"+next;var oldCode="entrada_"+a.VersionRutinaId;
        await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "PuntosInteraccionRecursos" SELECT "VersionRecursoId",{code},"X","Y","Z","Orientacion" FROM "PuntosInteraccionRecursos" WHERE "VersionRecursoId"={a.VersionRecursoId} AND "Codigo"={oldCode}""",ct);
        if(interaction) {
            await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "PasosRutinasPersonajes" SELECT gen_random_uuid(),{next},"Orden","TipoAccion","Animacion","DuracionSegundos","Repetir","RolDestino","CodigoPunto","X","Y","Z","DesplazamientoVertical","Oculto","Abierto","LlevaTaza" FROM "PasosRutinasPersonajes" WHERE "VersionRutinaId"={a.VersionRutinaId}""",ct);
            var point=b.GetProperty("point").EnumerateArray().Select(x=>x.GetDouble()).ToArray();var rotation=b.GetProperty("orientation").GetDouble();Require(point.Length==3&&point.All(x=>double.IsFinite(x)&&Math.Abs(x)<=100)&&double.IsFinite(rotation),"Punto de interacciÃ³n no vÃ¡lido.");
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "PuntosInteraccionRecursos" SET "X"={point[0]},"Y"={point[1]},"Z"={point[2]},"Orientacion"={rotation} WHERE "VersionRecursoId"={a.VersionRecursoId} AND "Codigo"={code}""",ct);
            foreach(var d in b.GetProperty("targets").EnumerateArray()) {
                var role=d.GetProperty("RolDestino").GetString()!;var target=d.GetProperty("InstanciaMuebleId").GetGuid();
                Require(await db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM "DestinosRutinasInstancias" d JOIN "InstanciasDiseno" old ON old."RevisionId"=d."RevisionId" AND old."InstanciaId"=d."InstanciaMuebleId" JOIN "InstanciasDiseno" fresh ON fresh."RevisionId"=d."RevisionId" AND fresh."InstanciaId"={target} AND fresh."VersionRecursoId"=old."VersionRecursoId" WHERE d."RutinaInstanciaId"={id} AND d."RolDestino"={role}""").SingleAsync(ct)==1,"El destino debe usar un modelo compatible con esta rutina.");
                Require(role!="origen"||target==a.InstanciaMuebleId,"El origen debe ser el mueble de esta interacciÃ³n.");
                Require(await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "DestinosRutinasInstancias" SET "InstanciaMuebleId"={target} WHERE "RutinaInstanciaId"={id} AND "RolDestino"={role}""",ct)==1,"Destino no vÃ¡lido.");
            }
            var enabled=b.GetProperty("enabled").GetBoolean();await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "RutinasInstanciasOficina" SET "Habilitada"={enabled} WHERE "Id"={id}""",ct);
        } else {
            var steps=b.GetProperty("steps");Require(steps.GetArrayLength() is >0 and <=32,"La rutina debe tener entre 1 y 32 pasos.");
            var roles=await db.Database.SqlQuery<string>($"""SELECT "RolDestino" AS "Value" FROM "DestinosRutinasInstancias" WHERE "RutinaInstanciaId"={id}""").ToArrayAsync(ct);
            var order=0;
            foreach(var s in steps.EnumerateArray()) {
                var kind=s.GetProperty("TipoAccion").GetString()!;var clip=s.GetProperty("Animacion").GetString()??"";var duration=s.GetProperty("DuracionSegundos").GetDouble();
                var loop=s.GetProperty("Repetir").GetBoolean();var hidden=s.GetProperty("Oculto").GetBoolean();var offset=s.GetProperty("DesplazamientoVertical").GetDouble();var role=s.GetProperty("RolDestino").GetString();
                double? coord(string key)=>s.TryGetProperty(key,out var value)&&value.ValueKind!=JsonValueKind.Null?value.GetDouble():null;
                bool? boolean(string key)=>s.TryGetProperty(key,out var value)&&value.ValueKind!=JsonValueKind.Null?value.GetBoolean():null;
                var x=coord("X");var y=coord("Y");var z=coord("Z");var open=boolean("Abierto");var cup=boolean("LlevaTaza");
                Require(double.IsFinite(duration)&&double.IsFinite(offset)&&Math.Abs(offset)<=5&&new[]{x,y,z}.All(v=>v==null||double.IsFinite(v.Value)&&Math.Abs(v.Value)<=100),"Valores de paso fuera de rango.");
                Require(role==null||roles.Contains(role),"El paso refiere un destino inexistente.");Require(clip.Length<=100&&(kind!="ACTOR_CLIP"||clip.Length>0),"Selecciona la animaciÃ³n del paso.");
                Require(kind!="SET_STATE"||open.HasValue,"Indica si el mueble debe quedar abierto o cerrado.");
                Require(kind!="MOVE_LOCAL"||(x.HasValue&&y.HasValue&&z.HasValue),"Indica las tres coordenadas del movimiento.");
                var stepId=Guid.NewGuid();var n=order++;
                await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "PasosRutinasPersonajes" VALUES({stepId},{next},{n},{kind},{clip},{duration},{loop},{role},NULL,{x},{y},{z},{offset},{hidden},{open},{cup})""",ct);
            }
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "RutinasInstanciasOficina" SET "Administrada"=true,"VersionRutinaId"={next} WHERE "Id"={id}""",ct);
        var json=await db.Database.SqlQuery<string>($"""SELECT documento_ambiental({revision}) AS "Value" """).SingleAsync(ct);
        using var scene=JsonDocument.Parse(json);
        var document=scene.RootElement.GetProperty("document");
        Nagaira.Office.Features.Apariencias.Domain.DocumentoApariencia.Validar(document);
        var resources=scene.RootElement.GetProperty("resources").EnumerateArray().ToDictionary(r=>r.GetProperty("id").GetString()!,r=>(r.GetProperty("type").GetString()!,r.TryGetProperty("clips",out var clips)?clips.EnumerateArray().Select(c=>c.GetString()!).ToArray():Array.Empty<string>()));
        Nagaira.Office.Features.Apariencias.Domain.DocumentoApariencia.ValidarRecursos(document,resources);
    }
}
