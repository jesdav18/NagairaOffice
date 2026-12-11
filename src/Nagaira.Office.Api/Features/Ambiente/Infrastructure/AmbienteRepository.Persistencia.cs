using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Nagaira.Office.Features.Ambiente.Domain;
using Npgsql;
using NpgsqlTypes;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed partial class AmbienteRepository
{
    private NpgsqlBatch CrearLote()
    {
        var connection = (NpgsqlConnection)db.Database.GetDbConnection();
        var transaction = (NpgsqlTransaction)db.Database.CurrentTransaction!.GetDbTransaction();
        return new NpgsqlBatch(connection, transaction)
        {
            Timeout = db.Database.GetCommandTimeout() ?? connection.CommandTimeout
        };
    }

    private static void AgregarComando(NpgsqlBatch batch, string sql, params NpgsqlParameter[] parameters)
    {
        var command = new NpgsqlBatchCommand(sql);
        foreach (var parameter in parameters)
        {
            command.Parameters.Add(parameter);
        }
        batch.BatchCommands.Add(command);
    }

    private static NpgsqlParameter Json(string name, object value)
    {
        return new NpgsqlParameter(name, NpgsqlDbType.Jsonb)
        {
            Value = JsonSerializer.Serialize(value)
        };
    }

    private static void AgregarDetencion(NpgsqlBatch batch, Sesion session, DateTimeOffset now)
    {
        AgregarComando(batch, """
            DELETE FROM "ReservasInteraccion" WHERE "SesionId" = @sesion
            """, new NpgsqlParameter("sesion", session.Id));
        AgregarComando(batch, """
            UPDATE "SesionesAmbientales" SET "Estado" = 'DETENIDA', "UltimaActividad" = @ahora
            WHERE "Id" = @sesion
            """, new NpgsqlParameter("sesion", session.Id), new NpgsqlParameter("ahora", now));
    }

    private async Task DetenerSesionAsync(Sesion session, DateTimeOffset now, CancellationToken ct)
    {
        await using var batch = CrearLote();
        AgregarDetencion(batch, session, now);
        await batch.ExecuteNonQueryAsync(ct);
    }

    private async Task PersistirAsync(
        Guid oficina,
        Sesion session,
        bool created,
        Sesion? stopped,
        DateTimeOffset stoppedAt,
        Guid appearance,
        IReadOnlyList<ActorAmbiental> actors,
        IReadOnlyDictionary<Guid, Guid?> previousWorkplaces,
        bool starting,
        double reservationSeconds,
        DateTimeOffset now,
        CancellationToken ct)
    {
        await using var batch = CrearLote();
        if (stopped is not null)
        {
            AgregarDetencion(batch, stopped, stoppedAt);
        }
        if (created)
        {
            AgregarComando(batch, """
                INSERT INTO "SesionesAmbientales" ("Id", "OficinaId", "RevisionId", "Estado", "UltimaActividad")
                VALUES (@sesion, @oficina, @revision, 'ACTIVA', @ahora)
                """, new NpgsqlParameter("sesion", session.Id), new NpgsqlParameter("oficina", oficina),
                new NpgsqlParameter("revision", session.RevisionId), new NpgsqlParameter("ahora", now));
        }

        AgregarActores(batch, session.Id, actors, created);
        var workplaces = actors
            .Where(actor => actor.PuestoId.HasValue && (starting || previousWorkplaces[actor.InstanciaId] != actor.PuestoId))
            .Select(actor => new Puesto(actor.InstanciaId, actor.PuestoId!.Value))
            .ToArray();
        if (workplaces.Length > 0)
        {
            AgregarComando(batch, """
                INSERT INTO "PuestosPersonajes" ("AparienciaId", "InstanciaPersonajeId", "InstanciaPuestoId")
                SELECT @apariencia, p."InstanciaPersonajeId", p."InstanciaPuestoId"
                FROM jsonb_to_recordset(@puestos) AS p("InstanciaPersonajeId" uuid, "InstanciaPuestoId" uuid)
                ON CONFLICT ("AparienciaId", "InstanciaPersonajeId")
                DO UPDATE SET "InstanciaPuestoId" = EXCLUDED."InstanciaPuestoId"
                """, new NpgsqlParameter("apariencia", appearance), Json("puestos", workplaces));
        }

        AgregarReservas(batch, session.Id, actors, now.AddSeconds(reservationSeconds));
        if (!created)
        {
            AgregarComando(batch, """
                UPDATE "SesionesAmbientales" SET "UltimaActividad" = @ahora WHERE "Id" = @sesion
                """, new NpgsqlParameter("sesion", session.Id), new NpgsqlParameter("ahora", now));
        }
        await batch.ExecuteNonQueryAsync(ct);
    }

    private static void AgregarActores(NpgsqlBatch batch, Guid session, IReadOnlyList<ActorAmbiental> actors, bool created)
    {
        if (actors.Count == 0)
        {
            return;
        }
        var states = actors.Select(actor => new
        {
            actor.Id,
            InstanciaPersonajeId = actor.InstanciaId,
            actor.AgenteId,
            EstadoJson = JsonSerializer.Serialize(actor)
        }).ToArray();

        if (created)
        {
            AgregarComando(batch, """
                INSERT INTO "ActoresAmbientales" ("Id", "SesionId", "InstanciaPersonajeId", "AgenteId", "EstadoJson")
                SELECT a."Id", @sesion, a."InstanciaPersonajeId", a."AgenteId", a."EstadoJson"
                FROM jsonb_to_recordset(@actores)
                    AS a("Id" uuid, "InstanciaPersonajeId" uuid, "AgenteId" uuid, "EstadoJson" text)
                """, new NpgsqlParameter("sesion", session), Json("actores", states));
        }
        else
        {
            AgregarComando(batch, """
                UPDATE "ActoresAmbientales" a SET "EstadoJson" = s."EstadoJson"
                FROM jsonb_to_recordset(@actores) AS s("Id" uuid, "EstadoJson" text)
                WHERE a."Id" = s."Id" AND a."SesionId" = @sesion
                """, new NpgsqlParameter("sesion", session), Json("actores", states));
        }
    }

    private static void AgregarReservas(NpgsqlBatch batch, Guid session, IReadOnlyList<ActorAmbiental> actors, DateTimeOffset expiry)
    {
        AgregarComando(batch, """
            DELETE FROM "ReservasInteraccion" WHERE "SesionId" = @sesion
            """, new NpgsqlParameter("sesion", session));
        var reservations = actors.Where(actor => actor.ObjetoId.HasValue).Select(actor => new
        {
            Id = Guid.NewGuid(),
            InstanciaObjetoId = actor.ObjetoId!.Value,
            actor.Grupo,
            ActorId = actor.Id,
            VenceEn = expiry,
            VersionConcurrencia = Guid.NewGuid()
        }).ToArray();
        if (reservations.Length > 0)
        {
            AgregarComando(batch, """
                INSERT INTO "ReservasInteraccion"
                    ("Id", "SesionId", "InstanciaObjetoId", "Grupo", "ActorId", "VenceEn", "VersionConcurrencia")
                SELECT r."Id", @sesion, r."InstanciaObjetoId", r."Grupo", r."ActorId", r."VenceEn", r."VersionConcurrencia"
                FROM jsonb_to_recordset(@reservas)
                    AS r("Id" uuid, "InstanciaObjetoId" uuid, "Grupo" text, "ActorId" uuid,
                        "VenceEn" timestamptz, "VersionConcurrencia" uuid)
                """, new NpgsqlParameter("sesion", session), Json("reservas", reservations));
        }
    }
}
