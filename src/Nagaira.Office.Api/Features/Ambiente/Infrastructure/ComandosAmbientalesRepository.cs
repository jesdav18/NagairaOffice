using System.Collections.Immutable;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed class ComandosAmbientalesRepository(OfficeDbContext db, IEntornoAmbientalRepository entornos,
    ICheckpointAmbientalRepository checkpoints, IConfiguracionRuntimeAmbientalRepository configuraciones) : IComandosAmbientalesRepository
{
    public async Task<ComandoAmbiental> AdmitirIdempotenteAsync(ComandoAmbiental comando, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.SqlQuery<bool>($"""SELECT "Id" AS "Value" FROM "ValoresInicialesAmbiente" FOR UPDATE""").ToArrayAsync(ct);
        await db.Database.SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "Oficinas" WHERE "Id" = {comando.OficinaId} FOR UPDATE""").ToArrayAsync(ct);
        var previo = await BuscarAsync(comando.OficinaId, comando.ClaveIdempotencia, ct);
        if (previo is not null)
        {
            previo.VerificarRepeticion(comando.HashSolicitud);
            return previo;
        }
        var entorno = await entornos.LeerContextoAsync(comando.OficinaId, ct);
        var global = await configuraciones.LeerGlobalAsync(ct);
        var anfitrion = global.Anfitrion ?? throw new DomainConflictException("El anfitrion ambiental no esta configurado.");
        anfitrion.ValidarCapacidad(entorno.Configuracion);
        var sesion = await checkpoints.CargarAsync(comando.OficinaId, ct);
        var contexto = new ContextoRecuperacionAmbiental(comando.OficinaId, entorno.RevisionId, entorno.VersionConfiguracion,
            sesion?.Identidad.Id, sesion?.Marca.Generacion, sesion?.FechaCierre is not null);
        var causa = RecuperacionAmbiental.ValidarAdmision(comando, contexto);
        if (causa is not null)
        {
            comando.Rechazar(causa, "La oficina cambio antes de admitir el comando.", comando.FechaRecepcion,
                TimeSpan.FromSeconds(entorno.Configuracion.RetencionDetalleComandosSegundos));
        }
        else
        {
            var pendientes = db.Set<ComandoAmbiental>().Where(c => c.Estado == EstadoComandoAmbiental.PENDIENTE);
            ReglasRegistro.Requerir(await pendientes.CountAsync(ct) < anfitrion.MaxComandosPendientesTotal,
                "El anfitrion alcanzo la capacidad de comandos pendientes.");
            ReglasRegistro.Requerir(await pendientes.CountAsync(c => c.OficinaId == comando.OficinaId, ct) < entorno.Configuracion.MaxComandosPendientes,
                "La oficina alcanzo la capacidad de comandos pendientes.");
        }
        db.Add(comando);
        await db.SaveChangesAsync(ct);
        try
        {
            await tx.CommitAsync(ct);
        }
        catch (Exception error)
        {
            throw new ConfirmacionPendienteException(error);
        }
        return comando;
    }

    public Task<ComandoAmbiental?> BuscarAsync(Guid oficina, Guid claveIdempotencia, CancellationToken ct)
    {
        return db.Set<ComandoAmbiental>().AsNoTracking().SingleOrDefaultAsync(c => c.OficinaId == oficina && c.ClaveIdempotencia == claveIdempotencia, ct);
    }

    public async Task<ImmutableArray<ComandoAmbiental>> PendientesOrdenadosAsync(Guid oficina, CancellationToken ct)
    {
        return (await db.Set<ComandoAmbiental>().AsNoTracking()
            .Where(c => c.OficinaId == oficina && c.Estado == EstadoComandoAmbiental.PENDIENTE)
            .OrderBy(c => c.Orden).ToArrayAsync(ct)).ToImmutableArray();
    }

    public async Task RechazarAsync(Guid oficina, ImmutableArray<Guid> comandos, string causa, string? detalle,
        TimeSpan retencion, DateTimeOffset ahora, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.Database.SqlQuery<Guid>($"""SELECT "Id" AS "Value" FROM "Oficinas" WHERE "Id" = {oficina} FOR UPDATE""").ToArrayAsync(ct);
        var ids = comandos.ToArray();
        var pendientes = await db.Set<ComandoAmbiental>()
            .Where(c => c.OficinaId == oficina && ids.Contains(c.Id) && c.Estado == EstadoComandoAmbiental.PENDIENTE).ToArrayAsync(ct);
        foreach (var comando in pendientes)
        {
            comando.Rechazar(causa, detalle, ahora, retencion);
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<int> DepurarDetallesVencidosAsync(DateTimeOffset ahora, int tamanoLote, CancellationToken ct)
    {
        ReglasRegistro.Requerir(tamanoLote > 0, "El lote de depuracion debe ser positivo.");
        return await db.Database.ExecuteSqlInterpolatedAsync($"""
            WITH vencidos AS (
                SELECT "Id" FROM "ComandosAmbientales" WHERE "Estado" <> 'PENDIENTE'
                    AND "FechaDepuracion" IS NULL AND "FechaDepuracionProgramada" <= {ahora}
                ORDER BY "FechaDepuracionProgramada", "Id" LIMIT {tamanoLote} FOR UPDATE SKIP LOCKED
            )
            UPDATE "ComandosAmbientales" c SET "Parametros" = NULL, "Resultado" = NULL,
                "ErrorDetalle" = NULL, "FechaDepuracion" = {ahora}
            FROM vencidos v WHERE c."Id" = v."Id"
            """, ct);
    }
}
