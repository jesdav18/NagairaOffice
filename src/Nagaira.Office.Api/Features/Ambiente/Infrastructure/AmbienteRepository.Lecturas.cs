using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Ambiente.Domain;
using Npgsql;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed partial class AmbienteRepository
{
    public sealed record EstadoPersistido(Guid? RevisionActualId, string Configuracion, string? Sesion, string Agentes);
    public sealed record EscenaPersistida(Guid AparienciaId, string Escena, string Actores, string Puestos);

    private const string ConsultaAgentes = """
        SELECT a."Id", a."Nombre", e."Id" AS "EjecucionId", e."Estado", e."FechaHoraInicio"
        FROM "Agentes" a LEFT JOIN LATERAL (
            SELECT "Id", "Estado", "FechaHoraInicio" FROM "Ejecuciones"
            WHERE "AgenteId" = a."Id" AND "OficinaId" = @oficina AND "Activo"
            ORDER BY CASE WHEN "Estado" = 'EN_CURSO' THEN 0 ELSE 1 END, "FechaHoraInicio" DESC, "Id" LIMIT 1
        ) e ON true WHERE a."OficinaId" = @oficina AND a."Activo" ORDER BY a."Nombre"
        """;

    private const string ConsultaEstado = """
        SELECT a."RevisionActualId", to_jsonb(c)::text AS "Configuracion",
            (SELECT to_jsonb(s)::text FROM (
                SELECT "Id", "RevisionId", "UltimaActividad",
                    (to_jsonb("SesionesAmbientales")->>'VersionCheckpoint')::bigint AS "VersionCheckpoint"
                FROM "SesionesAmbientales"
                WHERE "OficinaId" = @oficina AND "Estado" = 'ACTIVA'
            ) s) AS "Sesion",
            (SELECT COALESCE(jsonb_agg(to_jsonb(g) ORDER BY g."Nombre"), '[]'::jsonb)::text
                FROM (
        """ + ConsultaAgentes + """
                ) g) AS "Agentes"
        FROM "Oficinas" o
        JOIN "ConfiguracionAmbienteOficina" c ON c."OficinaId" = o."Id"
        LEFT JOIN "OficinasApariencias" a ON a."Id" = o."AparienciaSeleccionadaId" AND a."Activo"
        WHERE o."Id" = @oficina
        """;

    public async Task<IReadOnlyList<EstadoAgente>> AgentesAsync(Guid oficina, CancellationToken ct)
    {
        return await db.Database.SqlQueryRaw<EstadoAgente>(ConsultaAgentes, new NpgsqlParameter("oficina", oficina)).ToArrayAsync(ct);
    }

    private Task<EstadoPersistido> LeerEstadoAsync(Guid oficina, CancellationToken ct)
    {
        return db.Database.SqlQueryRaw<EstadoPersistido>(ConsultaEstado, new NpgsqlParameter("oficina", oficina)).SingleAsync(ct);
    }

    private Task<EscenaPersistida> LeerEscenaAsync(Guid revision, Guid? sesion, CancellationToken ct)
    {
        return db.Database.SqlQuery<EscenaPersistida>($"""
            SELECT r."AparienciaId", escena_ambiental(r."Id") AS "Escena",
                (SELECT COALESCE(jsonb_agg(a."EstadoJson"::jsonb ORDER BY a."Id"), '[]'::jsonb)::text
                    FROM "ActoresAmbientales" a WHERE a."SesionId" = {sesion}) AS "Actores",
                CASE WHEN {sesion.HasValue} THEN '[]' ELSE
                    (SELECT COALESCE(jsonb_agg(jsonb_build_object(
                        'InstanciaPersonajeId', p."InstanciaPersonajeId",
                        'InstanciaPuestoId', p."InstanciaPuestoId")), '[]'::jsonb)::text
                    FROM "PuestosPersonajes" p WHERE p."AparienciaId" = r."AparienciaId")
                END AS "Puestos"
            FROM "RevisionesApariencia" r WHERE r."Id" = {revision}
            """).SingleAsync(ct);
    }
}
