using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class EntornoAmbientalRepository(OfficeDbContext db, IAmbienteRepository legado, CacheEntornosAmbientales cache) : IEntornoAmbientalRepository
{
    public sealed record Fila(Guid AparienciaId, Guid RevisionId, long VersionConfiguracion,
        string? Runtime, string Escena, string Puestos);
    public sealed record VersionEntorno(Guid AparienciaId, Guid RevisionId, long VersionConfiguracion);
    public sealed record Puesto(Guid InstanciaPersonajeId, Guid InstanciaPuestoId);

    public async Task<EntornoAmbientalActual> LeerAsync(Guid oficina, CancellationToken ct)
    {
        var entorno = await LeerContextoAsync(oficina, ct);
        return entorno with { Agentes = (await legado.AgentesAsync(oficina, ct)).ToImmutableArray() };
    }

    public async Task<EntornoAmbientalActual> LeerContextoAsync(Guid oficina, CancellationToken ct)
    {
        var version = await db.Database.SqlQuery<VersionEntorno>($"""
            SELECT a."Id" AS "AparienciaId", a."RevisionActualId" AS "RevisionId", c."VersionConfiguracion"
            FROM "Oficinas" o JOIN "OficinasApariencias" a ON a."Id" = o."AparienciaSeleccionadaId" AND a."Activo"
            JOIN "ConfiguracionAmbienteOficina" c ON c."OficinaId" = o."Id"
            WHERE o."Id" = {oficina} AND o."Activo" AND a."RevisionActualId" IS NOT NULL
            """).SingleOrDefaultAsync(ct) ?? throw new DomainConflictException("La oficina no tiene una revision ambiental disponible.");
        var conservado = cache.Obtener(oficina, version.AparienciaId, version.RevisionId, version.VersionConfiguracion);
        if (conservado is not null)
        {
            return conservado;
        }
        var fila = await db.Database.SqlQuery<Fila>($"""
            SELECT a."Id" AS "AparienciaId", a."RevisionActualId" AS "RevisionId",
                c."VersionConfiguracion", c."ConfiguracionRuntime"::text AS "Runtime",
                escena_ambiental(a."RevisionActualId") AS "Escena",
                (SELECT COALESCE(jsonb_agg(to_jsonb(p) ORDER BY p."InstanciaPersonajeId"), '[]'::jsonb)::text
                    FROM "PuestosPersonajes" p WHERE p."AparienciaId" = a."Id") AS "Puestos"
            FROM "Oficinas" o JOIN "OficinasApariencias" a ON a."Id" = o."AparienciaSeleccionadaId" AND a."Activo"
            JOIN "ConfiguracionAmbienteOficina" c ON c."OficinaId" = o."Id"
            WHERE o."Id" = {oficina} AND o."Activo" AND a."RevisionActualId" IS NOT NULL
            """).SingleOrDefaultAsync(ct) ?? throw new DomainConflictException("La oficina no tiene una revision ambiental disponible.");
        var configuracion = ContratoJsonAmbiental.Leer<ConfiguracionRuntimeAmbiental>(fila.Runtime)
            ?? throw new DomainConflictException("La oficina requiere configuracion del motor ambiental.");
        var escena = new EscenaAmbiental(fila.Escena);
        configuracion.ValidarCon(escena.Configuracion);
        return new(oficina, fila.AparienciaId, fila.RevisionId, fila.VersionConfiguracion, fila.Escena,
            HuellaAmbiental.Calcular(fila.Escena), configuracion, [],
            JsonSerializer.Deserialize<Puesto[]>(fila.Puestos)!.ToImmutableDictionary(p => p.InstanciaPersonajeId, p => p.InstanciaPuestoId));
    }

    public async Task<ImmutableArray<Guid>> OficinasPendientesAsync(CancellationToken ct)
    {
        return (await db.Database.SqlQuery<Guid>($"""
            SELECT "OficinaId" AS "Value" FROM "SesionesAmbientales" WHERE "Estado" = 'ACTIVA'
            UNION SELECT "OficinaId" AS "Value" FROM "ComandosAmbientales" WHERE "Estado" = 'PENDIENTE'
            """).ToArrayAsync(ct)).ToImmutableArray();
    }

    public async Task ExigirCortePreparadoAsync(CancellationToken ct)
    {
        var legadoActivo = await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS(SELECT 1 FROM "SesionesAmbientales" WHERE "Estado" = 'ACTIVA' AND "VersionCheckpoint" IS NULL) AS "Value"
            """).SingleAsync(ct);
        if (legadoActivo)
        {
            throw new DomainConflictException("Detenga las sesiones del motor anterior antes del corte ambiental.");
        }
    }
}
