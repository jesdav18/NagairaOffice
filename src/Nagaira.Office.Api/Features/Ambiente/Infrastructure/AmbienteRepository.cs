using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class AmbienteRepository(OfficeDbContext db, MotorAmbiental motor, TimeProvider clock) : IAmbienteRepository
{
    public sealed record Sesion(Guid Id, Guid RevisionId, DateTimeOffset UltimaActividad);
    public sealed record Puesto(Guid InstanciaPersonajeId, Guid InstanciaPuestoId);
    public sealed record Seleccion(Guid? RevisionActualId, string Configuracion);
    public async Task<IReadOnlyList<EstadoAgente>> AgentesAsync(Guid oficina, CancellationToken ct) =>
        await db.Database.SqlQuery<EstadoAgente>($"""
            SELECT a."Id", a."Nombre", e."Id" AS "EjecucionId", e."Estado", e."FechaHoraInicio"
            FROM "Agentes" a LEFT JOIN LATERAL (
                SELECT "Id", "Estado", "FechaHoraInicio" FROM "Ejecuciones"
                WHERE "AgenteId" = a."Id" AND "OficinaId" = {oficina} AND "Activo"
                ORDER BY CASE WHEN "Estado" = 'EN_CURSO' THEN 0 ELSE 1 END, "FechaHoraInicio" DESC, "Id" LIMIT 1
            ) e ON true WHERE a."OficinaId" = {oficina} AND a."Activo" ORDER BY a."Nombre"
            """).ToArrayAsync(ct);
    public async Task<CuadroAmbiental> ActualizarAsync(Guid oficina, Guid? iniciarRevision, OrdenAmbiental? orden, bool detener, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "Oficinas" WHERE "Id" = {oficina} AND "Activo" FOR UPDATE""").ToArrayAsync(ct);
        var now = clock.GetUtcNow();
        var selected = await db.Database.SqlQuery<Seleccion>($"""SELECT a."RevisionActualId", to_jsonb(c)::text AS "Configuracion" FROM "Oficinas" o JOIN "ConfiguracionAmbienteOficina" c ON c."OficinaId"=o."Id" LEFT JOIN "OficinasApariencias" a ON a."Id" = o."AparienciaSeleccionadaId" AND a."Activo" WHERE o."Id" = {oficina}""").SingleAsync(ct);
        var configuration = JsonSerializer.Deserialize<ConfiguracionAmbiente>(selected.Configuracion)!;
        var session = (await db.Database.SqlQuery<Sesion>($"""SELECT "Id", "RevisionId", "UltimaActividad" FROM "SesionesAmbientales" WHERE "OficinaId" = {oficina} AND "Estado" = 'ACTIVA'""").ToArrayAsync(ct)).SingleOrDefault();
        if (session is not null && (detener || session.RevisionId != selected.RevisionActualId || now - session.UltimaActividad > TimeSpan.FromSeconds(configuration.DesconexionSegundos)))
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM "ReservasInteraccion" WHERE "SesionId" = {session.Id}""", ct);
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "SesionesAmbientales" SET "Estado" = 'DETENIDA', "UltimaActividad" = {now} WHERE "Id" = {session.Id}""", ct);
            session = null;
        }
        var agents = await AgentesAsync(oficina, ct);
        if (iniciarRevision.HasValue && selected.RevisionActualId != iniciarRevision) throw new DomainConflictException("Abra y seleccione la revision actual guardada antes de iniciar el ambiente.");
        if (session is null && !iniciarRevision.HasValue)
        { await tx.CommitAsync(ct); return new(Guid.Empty, selected.RevisionActualId ?? Guid.Empty, "DETENIDA", now, [], [], agents); }
        var revision = session?.RevisionId ?? iniciarRevision!.Value;
        var json = await db.Database.SqlQuery<string>($"""SELECT escena_ambiental({revision}) AS "Value" """).SingleAsync(ct);
        var scene = new EscenaAmbiental(json); List<ActorAmbiental> actors;
        var appearance = await db.Database.SqlQuery<Guid>($"""SELECT "AparienciaId" AS "Value" FROM "RevisionesApariencia" WHERE "Id" = {revision}""").SingleAsync(ct);
        if (session is null)
        {
            session = new(Guid.NewGuid(), revision, now); actors = motor.Crear(scene, now);
            var workplaces = await db.Database.SqlQuery<Puesto>($"""SELECT "InstanciaPersonajeId", "InstanciaPuestoId" FROM "PuestosPersonajes" WHERE "AparienciaId" = {appearance}""").ToArrayAsync(ct);
            foreach (var actor in actors)
            {
                var saved = workplaces.FirstOrDefault(p => p.InstanciaPersonajeId == actor.InstanciaId);
                if (actor.PuestoId is null && saved is not null && scene.Instancias.ContainsKey(saved.InstanciaPuestoId)) actor.PuestoId = saved.InstanciaPuestoId;
            }
            await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "SesionesAmbientales" ("Id", "OficinaId", "RevisionId", "Estado", "UltimaActividad") VALUES ({session.Id}, {oficina}, {revision}, 'ACTIVA', {now})""", ct);
            foreach (var actor in actors)
            {
                var state = JsonSerializer.Serialize(actor);
                await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "ActoresAmbientales" ("Id", "SesionId", "InstanciaPersonajeId", "AgenteId", "EstadoJson") VALUES ({actor.Id}, {session.Id}, {actor.InstanciaId}, {actor.AgenteId}, {state})""", ct);
            }
        }
        else actors = (await db.Database.SqlQuery<string>($"""SELECT "EstadoJson" AS "Value" FROM "ActoresAmbientales" WHERE "SesionId" = {session.Id} ORDER BY "Id" """).ToArrayAsync(ct)).Select(s => JsonSerializer.Deserialize<ActorAmbiental>(s)!).ToList();
        foreach (var actor in actors)
        {
            actor.Politica = scene.PoliticaPara(actor.InstanciaId);
            var config = scene.Instancias[actor.InstanciaId].GetProperty("actor");
            actor.Velocidad = config.GetProperty("speed").GetDouble();
            actor.Radio = config.GetProperty("radius").GetDouble();
            actor.Autonomo = config.GetProperty("autonomous").GetBoolean();
            actor.Reposo = config.GetProperty("idleClip").GetString()!;
            actor.Caminar = config.GetProperty("walkClip").GetString()!;
        }
        now = clock.GetUtcNow(); // Include database read latency in the simulation clock.
        if (now - session.UltimaActividad > TimeSpan.FromSeconds(configuration.ReservaSegundos)) foreach (var actor in actors) { motor.Cancelar(actor, now, "Reserva vencida por desconexion"); actor.Actualizado = now; }
        if (orden is not null) motor.Ordenar(scene, actors, orden, now);
        var previousWorkplaces = actors.ToDictionary(a => a.InstanciaId, a => a.PuestoId);
        var sequence = new List<PasoAmbiental>();
        var objects = motor.Avanzar(scene, actors, now, agents, sequence);
        await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM "ReservasInteraccion" WHERE "SesionId" = {session.Id}""", ct);
        foreach (var actor in actors)
        {
            if (actor.PuestoId.HasValue && (iniciarRevision.HasValue || previousWorkplaces[actor.InstanciaId] != actor.PuestoId))
                await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "PuestosPersonajes" ("AparienciaId", "InstanciaPersonajeId", "InstanciaPuestoId") VALUES ({appearance}, {actor.InstanciaId}, {actor.PuestoId.Value}) ON CONFLICT ("AparienciaId", "InstanciaPersonajeId") DO UPDATE SET "InstanciaPuestoId" = EXCLUDED."InstanciaPuestoId" """, ct);
            var state = JsonSerializer.Serialize(actor);
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "ActoresAmbientales" SET "EstadoJson" = {state} WHERE "Id" = {actor.Id} AND "SesionId" = {session.Id}""", ct);
            if (actor.ObjetoId.HasValue)
            {
                var reservation = Guid.NewGuid(); var stamp = Guid.NewGuid(); var expiry = now.AddSeconds(configuration.ReservaSegundos);
                await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "ReservasInteraccion" ("Id", "SesionId", "InstanciaObjetoId", "Grupo", "ActorId", "VenceEn", "VersionConcurrencia") VALUES ({reservation}, {session.Id}, {actor.ObjetoId}, {actor.Grupo}, {actor.Id}, {expiry}, {stamp})""", ct);
            }
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "SesionesAmbientales" SET "UltimaActividad" = {now} WHERE "Id" = {session.Id}""", ct);
        await tx.CommitAsync(ct);
        return new(session.Id, revision, "ACTIVA", now, actors, objects, agents, sequence);
    }
}
