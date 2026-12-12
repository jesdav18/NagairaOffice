using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class CheckpointAmbientalRepository(OfficeDbContext db, IEntornoAmbientalRepository entornos, PropiedadAnfitrionAmbiental propiedad, CacheEntornosAmbientales cache) : ICheckpointAmbientalRepository
{
    public sealed record Fila(Guid Id, Guid OficinaId, Guid AparienciaId, Guid RevisionId,
        long VersionCheckpoint, int VersionFormatoCheckpoint, long SecuenciaCheckpoint,
        Guid GeneracionReproduccion, DateTimeOffset InstanteSimulacion, DateTimeOffset FechaCheckpoint,
        long VersionConfiguracionAplicada, DateTimeOffset? FechaUltimaObservacion,
        DateTimeOffset? FechaCierre, string? MotivoCierre, string Actores, string Reservas);
    public sealed record VersionSesion(long? VersionCheckpoint, string Estado);

    public async Task<CheckpointAmbientalDurable?> CargarAsync(Guid oficina, CancellationToken ct)
    {
        var fila = await db.Database.SqlQuery<Fila>($"""
            SELECT s."Id", s."OficinaId", s."AparienciaId", s."RevisionId", s."VersionCheckpoint",
                s."VersionFormatoCheckpoint", s."SecuenciaCheckpoint", s."GeneracionReproduccion",
                s."InstanteSimulacion", s."FechaCheckpoint", s."VersionConfiguracionAplicada",
                s."FechaUltimaObservacion", s."FechaCierre", s."MotivoCierre",
                (SELECT COALESCE(jsonb_agg(to_jsonb(a) ORDER BY a."Id"), '[]'::jsonb)::text
                    FROM "ActoresAmbientales" a WHERE a."SesionId" = s."Id") AS "Actores",
                (SELECT COALESCE(jsonb_agg(to_jsonb(r) ORDER BY r."Id"), '[]'::jsonb)::text
                    FROM "ReservasInteraccion" r WHERE r."SesionId" = s."Id") AS "Reservas"
            FROM "SesionesAmbientales" s
            WHERE s."OficinaId" = {oficina} AND s."Estado" = 'ACTIVA' AND s."VersionCheckpoint" IS NOT NULL
            """).SingleOrDefaultAsync(ct);
        return fila is null ? null : new(new(fila.Id, fila.OficinaId, fila.AparienciaId, fila.RevisionId),
            new(fila.VersionCheckpoint, fila.VersionFormatoCheckpoint, fila.SecuenciaCheckpoint,
                fila.GeneracionReproduccion, fila.InstanteSimulacion, fila.FechaCheckpoint, fila.VersionConfiguracionAplicada),
            JsonSerializer.Deserialize<ImmutableArray<ActorAmbientalDurable>>(fila.Actores),
            JsonSerializer.Deserialize<ImmutableArray<ReservaAmbientalDurable>>(fila.Reservas),
            fila.FechaUltimaObservacion, fila.FechaCierre, fila.MotivoCierre);
    }

    public async Task<ConfirmacionCheckpointAmbiental> ConfirmarAtomicoAsync(EscrituraCheckpointAmbiental escritura, CancellationToken ct)
    {
        var checkpoint = escritura.Checkpoint;
        var identidad = checkpoint.Identidad;
        var marca = checkpoint.Marca;
        ReglasRegistro.Requerir(marca.Version == checked(escritura.VersionEsperada + 1), "La version del checkpoint no es consecutiva.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "Oficinas" WHERE "Id" = {identidad.OficinaId} FOR UPDATE
            """).ToArrayAsync(ct);
        await propiedad.ExigirAsync(db, ct);
        var actual = await db.Database.SqlQuery<VersionSesion>($"""
            SELECT "VersionCheckpoint", "Estado" FROM "SesionesAmbientales" WHERE "Id" = {identidad.Id} FOR UPDATE
            """).SingleOrDefaultAsync(ct);
        if ((actual is null && escritura.VersionEsperada != 0)
            || (actual is not null && (actual.VersionCheckpoint != escritura.VersionEsperada || actual.Estado != "ACTIVA")))
        {
            throw new DomainConflictException("El checkpoint ya cambio o la sesion esta cerrada. Concilie antes de volver a escribir.");
        }
        if (checkpoint.FechaCierre is null)
        {
            var entorno = await entornos.LeerContextoAsync(identidad.OficinaId, ct);
            if (entorno.RevisionId != identidad.RevisionId || entorno.AparienciaId != identidad.AparienciaId
                || entorno.VersionConfiguracion != marca.VersionConfiguracion || entorno.Huella != escritura.HuellaEntorno)
            {
                throw new DomainConflictException("El diseno o la configuracion cambiaron antes de confirmar el checkpoint.");
            }
        }
        var estado = checkpoint.FechaCierre.HasValue ? "DETENIDA" : "ACTIVA";
        if (actual is null)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO "SesionesAmbientales" ("Id", "OficinaId", "AparienciaId", "RevisionId", "Estado", "UltimaActividad",
                    "VersionCheckpoint", "VersionFormatoCheckpoint", "SecuenciaCheckpoint", "GeneracionReproduccion",
                    "InstanteSimulacion", "FechaCheckpoint", "VersionConfiguracionAplicada", "FechaUltimaObservacion", "FechaCierre", "MotivoCierre")
                VALUES ({identidad.Id}, {identidad.OficinaId}, {identidad.AparienciaId}, {identidad.RevisionId}, {estado}, {marca.InstanteSimulacion},
                    {marca.Version}, {marca.Formato}, {marca.Secuencia}, {marca.Generacion}, {marca.InstanteSimulacion},
                    {marca.FechaPersistencia}, {marca.VersionConfiguracion}, {checkpoint.UltimaObservacion}, {checkpoint.FechaCierre}, {checkpoint.MotivoCierre})
                """, ct);
        }
        else
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "SesionesAmbientales" SET "Estado" = {estado}, "UltimaActividad" = {marca.InstanteSimulacion},
                    "VersionCheckpoint" = {marca.Version}, "VersionFormatoCheckpoint" = {marca.Formato}, "SecuenciaCheckpoint" = {marca.Secuencia},
                    "GeneracionReproduccion" = {marca.Generacion}, "InstanteSimulacion" = {marca.InstanteSimulacion},
                    "FechaCheckpoint" = {marca.FechaPersistencia}, "VersionConfiguracionAplicada" = {marca.VersionConfiguracion},
                    "FechaUltimaObservacion" = {checkpoint.UltimaObservacion}, "FechaCierre" = {checkpoint.FechaCierre}, "MotivoCierre" = {checkpoint.MotivoCierre}
                WHERE "Id" = {identidad.Id} AND "OficinaId" = {identidad.OficinaId} AND "VersionCheckpoint" = {escritura.VersionEsperada}
                """, ct);
        }
        var actores = JsonSerializer.Serialize(checkpoint.Actores);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ActoresAmbientales" ("Id", "SesionId", "InstanciaPersonajeId", "AgenteId", "EstadoJson")
            SELECT a."Id", {identidad.Id}, a."InstanciaPersonajeId", a."AgenteId", a."EstadoJson"
            FROM jsonb_to_recordset(CAST({actores} AS jsonb)) AS a("Id" uuid, "InstanciaPersonajeId" uuid, "AgenteId" uuid, "EstadoJson" text)
            ON CONFLICT ("Id") DO UPDATE SET "EstadoJson" = EXCLUDED."EstadoJson"
            WHERE "ActoresAmbientales"."SesionId" = EXCLUDED."SesionId"
            """, ct);
        var puestosConfirmados = checkpoint.Actores.Select(a => JsonSerializer.Deserialize<ActorAmbiental>(a.EstadoJson)!)
            .Where(a => a.PuestoId.HasValue).ToImmutableDictionary(a => a.InstanciaId, a => a.PuestoId!.Value);
        var puestos = JsonSerializer.Serialize(puestosConfirmados.Select(p => new { InstanciaPersonajeId = p.Key, InstanciaPuestoId = p.Value }));
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "PuestosPersonajes" ("AparienciaId", "InstanciaPersonajeId", "InstanciaPuestoId")
            SELECT {identidad.AparienciaId}, p."InstanciaPersonajeId", p."InstanciaPuestoId"
            FROM jsonb_to_recordset(CAST({puestos} AS jsonb)) AS p("InstanciaPersonajeId" uuid, "InstanciaPuestoId" uuid)
            ON CONFLICT ("AparienciaId", "InstanciaPersonajeId") DO UPDATE SET "InstanciaPuestoId" = EXCLUDED."InstanciaPuestoId"
            """, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM "ReservasInteraccion" WHERE "SesionId" = {identidad.Id}""", ct);
        var reservas = JsonSerializer.Serialize(checkpoint.FechaCierre.HasValue ? [] : checkpoint.Reservas);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO "ReservasInteraccion" ("Id", "SesionId", "InstanciaObjetoId", "Grupo", "Plaza", "ActorId", "VenceEn", "VersionConcurrencia")
            SELECT r."Id", {identidad.Id}, r."InstanciaObjetoId", r."Grupo", r."Plaza", r."ActorId", r."VenceEn", r."VersionConcurrencia"
            FROM jsonb_to_recordset(CAST({reservas} AS jsonb)) AS r("Id" uuid, "InstanciaObjetoId" uuid, "Grupo" text,
                "Plaza" integer, "ActorId" uuid, "VenceEn" timestamptz, "VersionConcurrencia" uuid)
            """, ct);
        var ids = escritura.Resoluciones.Select(r => r.ComandoId).ToArray();
        var comandos = await db.Set<ComandoAmbiental>().Where(c => c.OficinaId == identidad.OficinaId && ids.Contains(c.Id)).ToArrayAsync(ct);
        ReglasRegistro.Requerir(comandos.Length == ids.Length, "Faltan comandos del checkpoint.");
        foreach (var resolucion in escritura.Resoluciones)
        {
            var comando = comandos.Single(c => c.Id == resolucion.ComandoId);
            if (resolucion.ErrorCodigo is not null)
            {
                comando.Rechazar(resolucion.ErrorCodigo, resolucion.ErrorDetalle, marca.FechaPersistencia, escritura.RetencionDetalle);
            }
            else
            {
                using var resultado = JsonDocument.Parse(resolucion.ResultadoJson ?? "{}");
                comando.Confirmar(identidad.Id, marca.Version, resultado.RootElement, marca.FechaPersistencia, escritura.RetencionDetalle);
            }
        }
        await db.SaveChangesAsync(ct);
        try
        {
            await tx.CommitAsync(ct);
        }
        catch (Exception error)
        {
            throw new ConfirmacionPendienteException(error);
        }
        cache.ActualizarPuestos(identidad, marca.VersionConfiguracion, puestosConfirmados);
        return new(identidad.Id, marca.Version, ids.ToImmutableArray());
    }

    public async Task<ConfirmacionCheckpointAmbiental?> ConsultarConfirmacionAsync(Guid oficina, Guid sesion,
        long version, Guid generacion, ImmutableArray<Guid> comandos, CancellationToken ct)
    {
        var presente = await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS(SELECT 1 FROM "SesionesAmbientales" WHERE "Id" = {sesion}
                AND "OficinaId" = {oficina} AND "VersionCheckpoint" >= {version}
                AND "GeneracionReproduccion" = {generacion}) AS "Value"
            """).SingleAsync(ct);
        if (!presente)
        {
            return null;
        }
        var ids = comandos.ToArray();
        var resueltos = await db.Set<ComandoAmbiental>().AsNoTracking()
            .Where(c => c.OficinaId == oficina && ids.Contains(c.Id)
                && (c.Estado == EstadoComandoAmbiental.RECHAZADO
                    || c.Estado == EstadoComandoAmbiental.CONFIRMADO && c.SesionResultadoId == sesion && c.VersionCheckpointResultado == version))
            .Select(c => c.Id).ToArrayAsync(ct);
        return resueltos.Length == ids.Length ? new(sesion, version, resueltos.ToImmutableArray()) : null;
    }
}
