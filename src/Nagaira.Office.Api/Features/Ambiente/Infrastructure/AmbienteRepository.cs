using System.Text.Json;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed partial class AmbienteRepository(OfficeDbContext db, MotorAmbiental motor, TimeProvider clock, IOptions<RuntimeAmbientalOptions> runtime) : IAmbienteRepository
{
    public sealed record Sesion(Guid Id, Guid RevisionId, DateTimeOffset UltimaActividad, long? VersionCheckpoint = null);
    public sealed record Puesto(Guid InstanciaPersonajeId, Guid InstanciaPuestoId);

    public async Task<CuadroAmbiental> ActualizarAsync(Guid oficina, Guid? iniciarRevision, OrdenAmbiental? orden, bool detener, CancellationToken ct)
    {
        if (runtime.Value.Habilitado)
        {
            throw new DomainConflictException("Use el protocolo ambiental por comandos y cuadros. El escritor anterior esta deshabilitado.");
        }
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await PropiedadAnfitrionAmbiental.ExigirModoAnteriorAsync(db, ct);
        await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "Oficinas"
            WHERE "Id" = {oficina} AND "Activo" FOR UPDATE
            """).ToArrayAsync(ct);

        var now = clock.GetUtcNow();
        var state = await LeerEstadoAsync(oficina, ct);
        var configuration = JsonSerializer.Deserialize<ConfiguracionAmbiente>(state.Configuracion)!;
        var agents = JsonSerializer.Deserialize<EstadoAgente[]>(state.Agentes)!;
        var session = state.Sesion is null ? null : JsonSerializer.Deserialize<Sesion>(state.Sesion);
        if (session?.VersionCheckpoint is not null)
        {
            throw new DomainConflictException("La sesion pertenece al motor durable. Requiere un corte controlado antes de usar el motor anterior.");
        }
        Sesion? stopped = null;
        if (session is not null && (detener || session.RevisionId != state.RevisionActualId || now - session.UltimaActividad > TimeSpan.FromSeconds(configuration.DesconexionSegundos)))
        {
            stopped = session;
            session = null;
        }

        if (iniciarRevision.HasValue && state.RevisionActualId != iniciarRevision)
        {
            throw new DomainConflictException("Abra y seleccione la revision actual guardada antes de iniciar el ambiente.");
        }

        if (session is null && !iniciarRevision.HasValue)
        {
            if (stopped is not null)
            {
                await DetenerSesionAsync(stopped, now, ct);
            }
            await tx.CommitAsync(ct);
            return new(Guid.Empty, state.RevisionActualId ?? Guid.Empty, "DETENIDA", now, [], [], agents);
        }

        var revision = session?.RevisionId ?? iniciarRevision!.Value;
        var saved = await LeerEscenaAsync(revision, session?.Id, ct);
        var scene = new EscenaAmbiental(saved.Escena);
        var created = session is null;
        List<ActorAmbiental> actors;
        if (created)
        {
            session = new(Guid.NewGuid(), revision, now);
            actors = motor.Crear(scene, now);
            RestaurarPuestos(scene, actors, JsonSerializer.Deserialize<Puesto[]>(saved.Puestos)!);
        }
        else
        {
            actors = JsonSerializer.Deserialize<List<ActorAmbiental>>(saved.Actores)!;
        }

        ConfigurarActores(scene, actors);
        var stoppedAt = now;
        now = clock.GetUtcNow();
        if (now - session!.UltimaActividad > TimeSpan.FromSeconds(configuration.ReservaSegundos))
        {
            foreach (var actor in actors)
            {
                motor.Cancelar(actor, now, "Reserva vencida por desconexion");
                actor.Actualizado = now;
            }
        }
        if (orden is not null)
        {
            motor.Ordenar(scene, actors, orden, now);
        }

        var previousWorkplaces = actors.ToDictionary(actor => actor.InstanciaId, actor => actor.PuestoId);
        var sequence = new List<PasoAmbiental>();
        var objects = motor.Avanzar(scene, actors, now, agents, sequence);
        await PersistirAsync(oficina, session, created, stopped, stoppedAt, saved.AparienciaId, actors,
            previousWorkplaces, iniciarRevision.HasValue, configuration.ReservaSegundos, now, ct);
        await tx.CommitAsync(ct);
        return new(session.Id, revision, "ACTIVA", now, actors, objects, agents, sequence);
    }

    private static void RestaurarPuestos(EscenaAmbiental scene, IReadOnlyList<ActorAmbiental> actors, IReadOnlyList<Puesto> workplaces)
    {
        var assigned = workplaces.ToDictionary(workplace => workplace.InstanciaPersonajeId);
        foreach (var actor in actors)
        {
            if (actor.PuestoId is null && assigned.TryGetValue(actor.InstanciaId, out var saved) && scene.Instancias.ContainsKey(saved.InstanciaPuestoId))
            {
                actor.PuestoId = saved.InstanciaPuestoId;
            }
        }
    }

    private static void ConfigurarActores(EscenaAmbiental scene, IReadOnlyList<ActorAmbiental> actors)
    {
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
    }
}
