using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class InvalidacionAmbientalRepository(OfficeDbContext db, IOptions<RuntimeAmbientalOptions> modo)
    : IInvalidacionAmbientalRepository
{
    public async Task InvalidarAsync(Guid oficina, CancellationToken ct)
    {
        ReglasRegistro.Requerir(db.Database.CurrentTransaction is not null,
            "La invalidacion debe confirmarse junto al cambio de configuracion.");
        if (modo.Value.Habilitado)
        {
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                UPDATE "ConfiguracionAmbienteOficina"
                SET "VersionConfiguracion" = "VersionConfiguracion" + 1
                WHERE "OficinaId" = {oficina}
                """, ct);
            return;
        }
        await PropiedadAnfitrionAmbiental.ExigirModoAnteriorAsync(db, ct);
        var durable = await db.Database.SqlQuery<bool>($"""
            SELECT EXISTS (
                SELECT 1 FROM "SesionesAmbientales" s
                WHERE s."OficinaId" = {oficina} AND s."Estado" = 'ACTIVA'
                    AND to_jsonb(s)->>'VersionCheckpoint' IS NOT NULL
            ) AS "Value"
            """).SingleAsync(ct);
        if (durable)
        {
            throw new DomainConflictException("Cierra la sesion durable mediante su anfitrion antes de volver al motor anterior.");
        }
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            DELETE FROM "ReservasInteraccion"
            WHERE "SesionId" IN (
                SELECT "Id" FROM "SesionesAmbientales"
                WHERE "OficinaId" = {oficina} AND "Estado" = 'ACTIVA'
            );
            UPDATE "SesionesAmbientales" SET "Estado" = 'DETENIDA'
            WHERE "OficinaId" = {oficina} AND "Estado" = 'ACTIVA';
            """, ct);
    }
}
