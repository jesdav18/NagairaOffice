using Microsoft.EntityFrameworkCore;
using Npgsql;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class PropiedadAnfitrionAmbiental : IAsyncDisposable
{
    private NpgsqlConnection? conexion;
    private int proceso;
    private static string Clave => typeof(AnfitrionAmbiental).FullName!;

    public static async Task ExigirModoAnteriorAsync(OfficeDbContext db, CancellationToken ct)
    {
        ReglasRegistro.Requerir(db.Database.CurrentTransaction is not null,
            "La propiedad del escritor anterior requiere una transaccion.");
        var disponible = await db.Database.SqlQuery<bool>($"""
            SELECT pg_try_advisory_xact_lock_shared(hashtextextended({Clave}, 0)) AS "Value"
            """).SingleAsync(ct);
        if (!disponible)
        {
            throw new DomainConflictException("El anfitrion durable tiene la propiedad ambiental. El escritor anterior no puede modificar las oficinas.");
        }
    }

    public async Task AdquirirAsync(OfficeDbContext db, CancellationToken ct)
    {
        var conexionExclusiva = new NpgsqlConnectionStringBuilder(db.Database.GetDbConnection().ConnectionString)
        {
            Pooling = false
        };
        conexion = new NpgsqlConnection(conexionExclusiva.ConnectionString);
        await conexion.OpenAsync(ct);
        await using var command = new NpgsqlCommand("SELECT pg_try_advisory_lock(hashtextextended(@clave, 0))", conexion);
        command.Parameters.AddWithValue("clave", Clave);
        if (await command.ExecuteScalarAsync(ct) is not true)
        {
            await DisposeAsync();
            throw new DomainConflictException("Otro anfitrion ambiental tiene la propiedad exclusiva de esta base de datos.");
        }
        proceso = conexion.ProcessID;
    }

    public async Task ExigirAsync(OfficeDbContext db, CancellationToken ct)
    {
        var vigente = proceso != 0 && await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS(SELECT 1 FROM pg_locks WHERE pid = {proceso}
                AND locktype = 'advisory' AND mode = 'ExclusiveLock' AND granted
                AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
                AND classid = ((hashtextextended({Clave}, 0) >> 32) & 4294967295)::oid
                AND objid = (hashtextextended({Clave}, 0) & 4294967295)::oid AND objsubid = 1) AS "Value"
            """).SingleAsync(ct);
        if (!vigente)
        {
            throw new PropiedadAmbientalPerdidaException();
        }
    }

    public async ValueTask DisposeAsync()
    {
        proceso = 0;
        if (conexion is not null)
        {
            await conexion.DisposeAsync();
            conexion = null;
        }
    }
}

public sealed class PropiedadAmbientalPerdidaException()
    : Exception("El anfitrion perdio la propiedad exclusiva. Se requiere recuperar su conexion antes de continuar.");
