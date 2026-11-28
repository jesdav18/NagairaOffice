using System.Data;
using Nagaira.Office.Features.Apariencias.Domain;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Apariencias.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;
using Npgsql;

namespace Nagaira.Office.Features.Apariencias.Infrastructure;

public sealed class AparienciasRepository(OfficeDbContext db, TimeProvider clock) : IAparienciasRepository
{
    public async Task EliminarAsync(Guid oficina, Guid id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            await ObtenerAsync(oficina, id, ct);
            var selected = await db.Database.SqlQuery<SeleccionRow>($"""SELECT "AparienciaSeleccionadaId" FROM "Oficinas" WHERE "Id" = {oficina}""").SingleAsync(ct);
            if (selected.AparienciaSeleccionadaId == id) throw new DomainConflictException("No se puede eliminar el dise?o en uso. Seleccione otro primero.");
            var now = clock.GetUtcNow();
            await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "OficinasApariencias" SET "Activo" = false, "FechaModificacion" = {now} WHERE "Id" = {id} AND "OficinaId" = {oficina} AND "Activo" """, ct);
            await tx.CommitAsync(ct);
        }
        catch (PostgresException e) when (e.SqlState is "40001" or "40P01") { throw Conflicto(); }
    }
    public async Task CambiarNombreAsync(Guid oficina, string nombre, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Oficinas" SET "Nombre" = {nombre}, "FechaModificacion" = {now} WHERE "Id" = {oficina} AND "Activo" """, ct);
        if (affected != 1) throw new ResourceNotFoundException("Oficina no disponible.");
    }
    public sealed record PuestoRow(Guid InstanciaPersonajeId, Guid InstanciaPuestoId);
    public sealed record SeleccionRow(Guid? AparienciaSeleccionadaId);
    public async Task<EstadoAparienciasDto> ListarAsync(Guid oficina, CancellationToken ct)
    {
        var selected = await db.Database.SqlQuery<SeleccionRow>($"""SELECT "AparienciaSeleccionadaId" FROM "Oficinas" WHERE "Id" = {oficina}""").SingleAsync(ct);
        var items = await db.Database.SqlQuery<AparienciaDto>($"""SELECT "Id", "OficinaId", "Nombre", "RevisionActualId" FROM "OficinasApariencias" WHERE "OficinaId" = {oficina} AND "Activo" ORDER BY "Nombre", "Id" """).ToArrayAsync(ct);
        return new(selected.AparienciaSeleccionadaId, items);
    }
    public async Task<AparienciaDto> ObtenerAsync(Guid oficina, Guid id, CancellationToken ct) =>
        await db.Database.SqlQuery<AparienciaDto>($"""SELECT "Id", "OficinaId", "Nombre", "RevisionActualId" FROM "OficinasApariencias" WHERE "Id" = {id} AND "OficinaId" = {oficina} AND "Activo" """).SingleOrDefaultAsync(ct) ?? throw new ResourceNotFoundException("Apariencia no disponible en esta oficina.");
    public async Task<IReadOnlyList<RevisionDto>> RevisionesAsync(Guid id, CancellationToken ct) =>
        await db.Database.SqlQuery<RevisionDto>($"""SELECT "Id", "Numero", "FechaCreacion" FROM "RevisionesApariencia" WHERE "AparienciaId" = {id} ORDER BY "Numero" DESC""").ToArrayAsync(ct);
    public async Task<RevisionGuardada> RevisionAsync(Guid apariencia, Guid? revision, CancellationToken ct) =>
        await db.Database.SqlQuery<RevisionGuardada>($"""SELECT "Id", "AparienciaId", "Numero", documento_ambiental("Id") AS "DocumentoJson", "FechaCreacion" FROM "RevisionesApariencia" WHERE "AparienciaId" = {apariencia} AND "Id" = {revision}""").SingleOrDefaultAsync(ct) ?? throw new ResourceNotFoundException("Esta apariencia no tiene esa revision. Las configuraciones antiguas se conservan para conversion manual.");
    public async Task<CargarAparienciaDto> GuardarAsync(Guid oficina, GuardarAparienciaDto datos, IReadOnlyList<RecursoEscena> recursos, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var id = datos.Id ?? Guid.NewGuid(); var revisionId = Guid.NewGuid(); var now = clock.GetUtcNow(); var name = datos.Nombre.Trim();
            var number = 1; var legacy = "{}";
            if (datos.Id.HasValue)
            {
                var current = await ObtenerAsync(oficina, id, ct);
                if (current.RevisionActualId != datos.RevisionEsperadaId) throw Conflicto();
                number = await db.Database.SqlQuery<int>($"""SELECT COALESCE(MAX("Numero"), 0) + 1 AS "Value" FROM "RevisionesApariencia" WHERE "AparienciaId" = {id}""").SingleAsync(ct);
            }
            else
            {
                await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "OficinasApariencias" ("Id", "OficinaId", "Nombre", "Configuracion", "Activo", "FechaCreacion") VALUES ({id}, {oficina}, {name}, {legacy}, true, {now})""", ct);
            }
            var storedPlaces = await db.Database.SqlQuery<PuestoRow>($"""SELECT "InstanciaPersonajeId", "InstanciaPuestoId" FROM "PuestosPersonajes" WHERE "AparienciaId" = {id}""").ToArrayAsync(ct);
            var document = PuestosPersonajes.Resolver(datos.Documento, storedPlaces.ToDictionary(p => p.InstanciaPersonajeId, p => p.InstanciaPuestoId));
            await db.Database.ExecuteSqlInterpolatedAsync($"""DELETE FROM "PuestosPersonajes" WHERE "AparienciaId" = {id}""", ct);
            foreach (var instance in document.GetProperty("instances").EnumerateArray())
                if (instance.TryGetProperty("actor", out var character) && character.TryGetProperty("workplaceId", out var workplace) && workplace.ValueKind == JsonValueKind.String)
                {
                    var instanceId = instance.GetProperty("id").GetGuid(); var placeId = workplace.GetGuid();
                    await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "PuestosPersonajes" ("AparienciaId", "InstanciaPersonajeId", "InstanciaPuestoId") VALUES ({id}, {instanceId}, {placeId})""", ct);
                }
            var json = JsonSerializer.Serialize(new { document, resources = recursos.Select(r => r.Metadatos) });
            await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "RevisionesApariencia" ("Id", "AparienciaId", "Numero", "VersionEsquema", "DocumentoJson", "FechaCreacion") VALUES ({revisionId}, {id}, {number}, 1, {json}, {now})""", ct);
            foreach (var instance in document.GetProperty("instances").EnumerateArray())
            {
                if (!instance.TryGetProperty("actor", out var actor) || !actor.TryGetProperty("agentId", out var agent) || agent.ValueKind == JsonValueKind.Null) continue;
                var agentId = agent.GetGuid(); var instanceId = instance.GetProperty("id").GetGuid();
                Guid? workplace = actor.TryGetProperty("workplaceId", out var place) && place.ValueKind == JsonValueKind.String ? place.GetGuid() : null;
                var permitted = await db.Database.SqlQuery<int>($"""SELECT COUNT(*)::integer AS "Value" FROM "Agentes" WHERE "Id" = {agentId} AND "OficinaId" = {oficina} AND "Activo" """).SingleAsync(ct);
                if (permitted != 1) throw new DomainValidationException("El agente asignado no pertenece a esta oficina o esta inactivo.");
                var assignmentId = Guid.NewGuid();
                await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "AsignacionesVisualesAgentes" ("Id", "RevisionId", "AgenteId", "InstanciaPersonajeId", "InstanciaPuestoId") VALUES ({assignmentId}, {revisionId}, {agentId}, {instanceId}, {workplace})""", ct);
            }
            var references = recursos.Select(r => Guid.TryParse(r.Id, out var version) ? version : r.Metadatos.GetProperty("catalogVersionId").GetGuid()).Distinct().ToArray();
            await db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "RecursosRevisionApariencia" ("RevisionId", "VersionRecursoId") SELECT {revisionId}, unnest({references}::uuid[])""", ct);
            var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "OficinasApariencias" SET "Nombre" = {name}, "RevisionActualId" = {revisionId}, "FechaModificacion" = {now} WHERE "Id" = {id} AND "OficinaId" = {oficina} AND "Activo" AND "RevisionActualId" IS NOT DISTINCT FROM {datos.RevisionEsperadaId}::uuid""", ct);
            if (affected != 1) throw Conflicto();
            var hydrated = await db.Database.SqlQuery<string>($"""SELECT documento_ambiental({revisionId}) AS "Value" """).SingleAsync(ct);
            using var savedDocument = JsonDocument.Parse(hydrated);
            await tx.CommitAsync(ct);
            return new(new(id, oficina, name, revisionId), new(revisionId, number, now), savedDocument.RootElement.GetProperty("document").Clone(), recursos.Select(r => r.Metadatos).ToArray());
        }
        catch (PostgresException e) when (e.SqlState is "40001" or "23505" or "40P01") { throw Conflicto(); }
    }
    public async Task SeleccionarAsync(Guid oficina, SeleccionarAparienciaDto datos, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        try
        {
            var appearance = await ObtenerAsync(oficina, datos.Id, ct);
            if (!appearance.RevisionActualId.HasValue) throw new DomainValidationException("Guarde una revision antes de seleccionar esta apariencia.");
            var affected = await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Oficinas" SET "AparienciaSeleccionadaId" = {datos.Id} WHERE "Id" = {oficina} AND "Activo" AND "AparienciaSeleccionadaId" IS NOT DISTINCT FROM {datos.SeleccionEsperadaId}::uuid""", ct);
            if (affected != 1) throw Conflicto();
            await tx.CommitAsync(ct);
        }
        catch (PostgresException e) when (e.SqlState is "40001" or "40P01") { throw Conflicto(); }
    }
    private static DomainConflictException Conflicto() => new("Otra persona modifico esta apariencia o seleccion. Recargue el listado; conserve sus cambios guardando una copia si es necesario.");
}

