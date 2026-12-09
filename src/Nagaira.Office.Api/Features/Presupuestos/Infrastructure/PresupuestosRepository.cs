using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Presupuestos.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Presupuestos.Infrastructure;

public sealed class PresupuestosRepository(OfficeDbContext db, IExposicionPresupuesto exposicion,
    TimeProvider reloj) : IPresupuestosRepository, IAdmisionPresupuesto
{
    public Task BloquearAsync(Guid oficina, CancellationToken ct)
    {
        return db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({"presupuesto-oficina:" + oficina},0))", ct);
    }

    public async Task<IReadOnlyList<PoliticaPresupuesto>> ListarAsync(Guid oficina, CancellationToken ct)
    {
        return await db.Set<PoliticaPresupuesto>().Where(x => x.OficinaId == oficina)
            .OrderBy(x => x.ClavePolitica).ThenBy(x => x.Revision).ToArrayAsync(ct);
    }

    public async Task GuardarAsync(PoliticaPresupuesto? nueva, CancellationToken ct)
    {
        if (nueva is not null)
        {
            db.Add(nueva);
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task ReservarAsync(Guid ejecucionId, Guid operacion, bool modelo,
        decimal costo, string moneda, CancellationToken ct)
    {
        ReglasRegistro.Requerir(db.Database.CurrentTransaction is not null,
            "La admision requiere la transaccion de la operacion.");
        var ejecucion = await db.Set<Ejecucion>().AsNoTracking()
            .SingleAsync(x => x.Id == ejecucionId, ct);
        await BloquearAsync(ejecucion.OficinaId, ct);
        var ahora = reloj.GetUtcNow();
        var politicas = await db.Set<PoliticaPresupuesto>().AsNoTracking()
            .Where(x => x.OficinaId == ejecucion.OficinaId && x.Vigente && x.Activo
                && x.Desde <= ahora && x.Hasta > ahora
                && (x.AgenteId == null || x.AgenteId == ejecucion.AgenteId)
                && (x.SolicitudId == null || x.SolicitudId == ejecucion.SolicitudId))
            .OrderBy(x => x.Id).ToArrayAsync(ct);
        foreach (var politica in politicas)
        {
            var consumos = await LeerConsumos(politica, ct);
            exposicion.Validar(politica, consumos, costo, moneda);
            if (!await db.Set<AdmisionPresupuesto>().AnyAsync(x =>
                x.PoliticaId == politica.Id && x.OperacionId == operacion, ct))
            {
                db.Add(AdmisionPresupuesto.Crear(politica.Id, operacion, modelo, ahora));
            }
        }
    }

    private async Task<IReadOnlyCollection<ConsumoPresupuesto>> LeerConsumos(
        PoliticaPresupuesto politica, CancellationToken ct)
    {
        var modelos = await (from llamada in db.Set<LlamadaModelo>()
            join ejecucion in db.Set<Ejecucion>().IgnoreQueryFilters()
                on llamada.EjecucionId equals ejecucion.Id
            where llamada.OficinaId == politica.OficinaId
                && (politica.AgenteId == null || ejecucion.AgenteId == politica.AgenteId)
                && (politica.SolicitudId == null || ejecucion.SolicitudId == politica.SolicitudId)
                && (llamada.FechaHoraInicio >= politica.Desde && llamada.FechaHoraInicio < politica.Hasta
                    || llamada.EstadoReserva != "LIQUIDADA"
                        && !(llamada.EstadoReserva == null && llamada.FechaHoraFin != null
                            && llamada.CostoTotal != null))
            select new ConsumoPresupuesto(llamada.Moneda, llamada.CostoTotal,
                llamada.CostoReservado, llamada.EstadoReserva == "LIQUIDADA"
                    || llamada.EstadoReserva == null && llamada.FechaHoraFin != null
                        && llamada.CostoTotal != null)).ToArrayAsync(ct);
        var herramientas = await (from invocacion in db.Set<InvocacionHerramienta>()
            join ejecucion in db.Set<Ejecucion>().IgnoreQueryFilters()
                on invocacion.EjecucionId equals ejecucion.Id
            where invocacion.OficinaId == politica.OficinaId && invocacion.FechaInicio != null
                && (politica.AgenteId == null || ejecucion.AgenteId == politica.AgenteId)
                && (politica.SolicitudId == null || ejecucion.SolicitudId == politica.SolicitudId)
                && (invocacion.FechaInicio >= politica.Desde && invocacion.FechaInicio < politica.Hasta
                    || invocacion.EstadoReserva != "LIQUIDADA")
            select new ConsumoPresupuesto(invocacion.Moneda, invocacion.CostoConfirmado,
                invocacion.CostoReservado, invocacion.EstadoReserva == "LIQUIDADA")).ToArrayAsync(ct);
        return modelos.Concat(herramientas).ToArray();
    }
}
