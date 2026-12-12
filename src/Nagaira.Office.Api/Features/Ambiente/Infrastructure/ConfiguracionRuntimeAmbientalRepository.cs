using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class ConfiguracionRuntimeAmbientalRepository(OfficeDbContext db, IAnfitrionAmbiental anfitrionActual) : IConfiguracionRuntimeAmbientalRepository
{
    public sealed record FilaOficina(long Version, long VersionGlobal, int MaximoPersonajes,
        double ReservaSegundos, double DesconexionSegundos, string? Configuracion, string? Plantilla, string? Anfitrion);
    public sealed record FilaGlobal(long Version, int MaximoPersonajes, double ReservaSegundos,
        double DesconexionSegundos, string? Plantilla, string? Anfitrion);
    public sealed record FilaConfiguracion(string Configuracion, int MaximoPersonajes, double ReservaSegundos, double DesconexionSegundos);

    public Task<bool> EsquemaDisponibleAsync(CancellationToken ct)
    {
        return db.Database.SqlQuery<bool>($"""
            SELECT count(*) = 5 AS "Value"
            FROM information_schema.columns
            WHERE table_schema = current_schema()
                AND ((table_name = 'ConfiguracionAmbienteOficina'
                    AND column_name IN ('VersionConfiguracion', 'ConfiguracionRuntime'))
                OR (table_name = 'ValoresInicialesAmbiente'
                    AND column_name IN ('VersionConfiguracion', 'ConfiguracionRuntimeOficina', 'ConfiguracionAnfitrion')))
            """).SingleAsync(ct);
    }

    public async Task<ConfiguracionOficinaAmbientalDto> LeerOficinaAsync(Guid oficina, CancellationToken ct)
    {
        var fila = await db.Database.SqlQuery<FilaOficina>($"""
            SELECT o."VersionConfiguracion" AS "Version", g."VersionConfiguracion" AS "VersionGlobal",
                o."MaximoPersonajes", o."ReservaSegundos", o."DesconexionSegundos",
                o."ConfiguracionRuntime"::text AS "Configuracion",
                g."ConfiguracionRuntimeOficina"::text AS "Plantilla", g."ConfiguracionAnfitrion"::text AS "Anfitrion"
            FROM "ConfiguracionAmbienteOficina" o CROSS JOIN "ValoresInicialesAmbiente" g
            WHERE o."OficinaId" = {oficina}
            """).SingleAsync(ct);
        return new(fila.Version, fila.VersionGlobal,
            new(fila.MaximoPersonajes, fila.ReservaSegundos, fila.DesconexionSegundos),
            ContratoJsonAmbiental.Leer<ConfiguracionRuntimeAmbiental>(fila.Configuracion),
            ContratoJsonAmbiental.Leer<ConfiguracionRuntimeAmbiental>(fila.Plantilla),
            ContratoJsonAmbiental.Leer<ConfiguracionAnfitrionAmbiental>(fila.Anfitrion));
    }

    public async Task<ConfiguracionGlobalAmbientalDto> LeerGlobalAsync(CancellationToken ct)
    {
        var fila = await db.Database.SqlQuery<FilaGlobal>($"""
            SELECT "VersionConfiguracion" AS "Version", "MaximoPersonajes", "ReservaSegundos", "DesconexionSegundos",
                "ConfiguracionRuntimeOficina"::text AS "Plantilla", "ConfiguracionAnfitrion"::text AS "Anfitrion"
            FROM "ValoresInicialesAmbiente"
            """).SingleAsync(ct);
        return new(fila.Version, new(fila.MaximoPersonajes, fila.ReservaSegundos, fila.DesconexionSegundos),
            ContratoJsonAmbiental.Leer<ConfiguracionRuntimeAmbiental>(fila.Plantilla),
            ContratoJsonAmbiental.Leer<ConfiguracionAnfitrionAmbiental>(fila.Anfitrion));
    }

    public async Task GuardarOficinaAsync(Guid oficina, GuardarRuntimeOficinaDto datos, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await BloquearGlobalAsync(ct);
        await db.Database.SqlQuery<Guid>($"""
            SELECT "Id" AS "Value" FROM "Oficinas" WHERE "Id" = {oficina} FOR UPDATE
            """).ToArrayAsync(ct);
        await db.Database.SqlQuery<Guid>($"""
            SELECT "OficinaId" AS "Value" FROM "ConfiguracionAmbienteOficina"
            WHERE "OficinaId" = {oficina} FOR UPDATE
            """).ToArrayAsync(ct);
        var actual = await LeerOficinaAsync(oficina, ct);
        ReglasRegistro.Requerir(!anfitrionActual.Habilitado || datos.Configuracion is not null,
            "No se puede retirar la configuracion mientras el motor durable esta habilitado.");
        ExigirVersion(datos.Version == actual.Version && datos.VersionGlobal == actual.VersionGlobal);
        datos.Configuracion?.ValidarCon(actual.Ambiente);
        if (datos.Configuracion is not null)
        {
            actual.Anfitrion?.ValidarCapacidad(datos.Configuracion);
            var pendientes = await db.Set<ComandoAmbiental>()
                .CountAsync(c => c.OficinaId == oficina && c.Estado == EstadoComandoAmbiental.PENDIENTE, ct);
            ReglasRegistro.Requerir(pendientes <= datos.Configuracion.MaxComandosPendientes,
                "La capacidad no puede reducirse por debajo de los comandos pendientes de esta oficina.");
        }
        var contenido = ContratoJsonAmbiental.Escribir(datos.Configuracion);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "ConfiguracionAmbienteOficina"
            SET "ConfiguracionRuntime" = CAST({contenido} AS jsonb), "VersionConfiguracion" = "VersionConfiguracion" + 1
            WHERE "OficinaId" = {oficina} AND "ConfiguracionRuntime" IS DISTINCT FROM CAST({contenido} AS jsonb)
            """, ct);
        var persistida = await LeerOficinaAsync(oficina, ct);
        ReglasRegistro.Requerir(persistida.Configuracion == datos.Configuracion,
            "La configuracion persistida no coincide con los parametros enviados.");
        await tx.CommitAsync(ct);
        anfitrionActual.ReintentarPreparacion();
    }

    public async Task GuardarGlobalAsync(GuardarRuntimeGlobalDto datos, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await BloquearGlobalAsync(ct);
        var actual = await LeerGlobalAsync(ct);
        ReglasRegistro.Requerir(!anfitrionActual.Habilitado || datos.Anfitrion is not null,
            "No se puede retirar la configuracion del anfitrion habilitado.");
        if (datos.Anfitrion is not null)
        {
            anfitrionActual.ValidarCapacidad(datos.Anfitrion);
            var pendientes = await db.Set<ComandoAmbiental>().CountAsync(c => c.Estado == EstadoComandoAmbiental.PENDIENTE, ct);
            ReglasRegistro.Requerir(pendientes <= datos.Anfitrion.MaxComandosPendientesTotal,
                "La capacidad no puede reducirse por debajo de los comandos pendientes.");
        }
        ExigirVersion(actual.Version == datos.Version);
        datos.Plantilla?.ValidarCon(actual.Ambiente);
        datos.Anfitrion?.Validar();
        if (datos.Plantilla is not null)
        {
            datos.Anfitrion?.ValidarCapacidad(datos.Plantilla);
        }
        if (datos.Anfitrion is not null)
        {
            var oficinas = await db.Database.SqlQuery<FilaConfiguracion>($"""
                SELECT "ConfiguracionRuntime"::text AS "Configuracion", "MaximoPersonajes", "ReservaSegundos", "DesconexionSegundos"
                FROM "ConfiguracionAmbienteOficina" WHERE "ConfiguracionRuntime" IS NOT NULL
                """).ToArrayAsync(ct);
            foreach (var oficina in oficinas)
            {
                datos.Anfitrion.ValidarCapacidad(ContratoJsonAmbiental.Leer<ConfiguracionRuntimeAmbiental>(oficina.Configuracion)!);
            }
        }
        var plantilla = ContratoJsonAmbiental.Escribir(datos.Plantilla);
        var anfitrion = ContratoJsonAmbiental.Escribir(datos.Anfitrion);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE "ValoresInicialesAmbiente"
            SET "ConfiguracionRuntimeOficina" = CAST({plantilla} AS jsonb),
                "ConfiguracionAnfitrion" = CAST({anfitrion} AS jsonb), "VersionConfiguracion" = "VersionConfiguracion" + 1
            WHERE "ConfiguracionRuntimeOficina" IS DISTINCT FROM CAST({plantilla} AS jsonb)
                OR "ConfiguracionAnfitrion" IS DISTINCT FROM CAST({anfitrion} AS jsonb)
            """, ct);
        var persistida = await LeerGlobalAsync(ct);
        ReglasRegistro.Requerir(persistida.Plantilla == datos.Plantilla && persistida.Anfitrion == datos.Anfitrion,
            "La configuracion global persistida no coincide con los parametros enviados.");
        await tx.CommitAsync(ct);
        anfitrionActual.ReintentarPreparacion();
    }

    private async Task BloquearGlobalAsync(CancellationToken ct)
    {
        await db.Database.SqlQuery<bool>($"""
            SELECT "Id" AS "Value" FROM "ValoresInicialesAmbiente" FOR UPDATE
            """).ToArrayAsync(ct);
    }

    private static void ExigirVersion(bool coincide)
    {
        if (!coincide)
        {
            throw new DomainConflictException("La configuracion cambio. Actualiza antes de guardar para conservar los cambios de otros usuarios.");
        }
    }
}
