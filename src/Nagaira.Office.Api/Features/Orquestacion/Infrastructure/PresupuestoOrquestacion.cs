using Nagaira.Office.Features.Presupuestos.Domain;
using Nagaira.Office.Features.Presupuestos.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain;
namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed class PresupuestoOrquestacion(OfficeDbContext db, IAdmisionPresupuesto? admision = null)
{
    private readonly IAdmisionPresupuesto presupuestos = admision
        ?? new PresupuestosRepository(db, new ExposicionPresupuesto(), TimeProvider.System);

    public async Task Iniciar(LlamadaModelo llamada,SolicitudRouter solicitud,CandidatoModelo modelo,CancellationToken ct)
    {
        var execution=await db.Set<Ejecucion>().AsNoTracking().SingleAsync(e=>e.Id==solicitud.EjecucionId,ct);
        if (execution.ConversacionId is null)
        {
            await ReservarConversacionDirecta(llamada, solicitud, modelo, ct);
            return;
        }
        await using var tx=await db.Database.BeginTransactionAsync(ct);
        var conversation=execution.ConversacionId.Value;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"orquestacion:"+conversation},0))",ct);
        var c=await db.Set<Conversacion>().AsNoTracking().SingleAsync(x=>x.Id==conversation,ct);
        ReglasRegistro.Requerir(c.Estado=="ACTIVA","El procesamiento esta pausado o cancelado.");
        var current=await db.Set<Ejecucion>().AsNoTracking().SingleAsync(e=>e.Id==execution.Id,ct);
        ReglasRegistro.Requerir(current.Estado=="EN_CURSO"&&current.TokenArrendamiento!=null&&current.TokenArrendamiento==solicitud.TokenProcesamiento&&current.ArrendamientoHasta>DateTimeOffset.UtcNow,"La ejecucion perdio su turno.");
        ReglasRegistro.Requerir(!await db.Set<LlamadaModelo>().AnyAsync(l=>l.EjecucionId==execution.Id&&l.NumeroIntento==llamada.NumeroIntento&&l.ClaveOperacion==solicitud.ClaveOperacion,ct), "Este intento ya fue registrado; no se reenviara.");
        var p=await db.Set<PoliticaOrquestacion>().SingleAsync(p=>p.Id==c.PoliticaOrquestacionId,ct);
        ReglasRegistro.Requerir(solicitud.MaxTokensSalida > 0
            && solicitud.MaxTokensSalida <= p.MaxTokensSalidaPorLlamada
            && (modelo.MaxTokensSalida is null || solicitud.MaxTokensSalida <= modelo.MaxTokensSalida),
            "La salida solicitada excede el limite autorizado o la capacidad del modelo.");
        var configuracion = $"Configura el modelo {modelo.Identificador} en Modelos.";
        ReglasRegistro.Requerir(modelo.VentanaContexto is > 0, $"Falta Ventana de contexto (tokens). {configuracion}");
        ReglasRegistro.Requerir(modelo.PrecioEntrada is >= 0 && modelo.PrecioSalida is >= 0, $"Falta Costo de entrada o Costo de salida. {configuracion}");
        ReglasRegistro.Requerir(modelo.UnidadPrecioTokens is > 0, $"Falta Tokens por unidad de precio. {configuracion}");
        ReglasRegistro.Requerir(modelo.Moneda == p.MonedaPresupuesto, $"La moneda del modelo {modelo.Identificador} ({modelo.Moneda ?? "sin configurar"}) debe coincidir con la del presupuesto ({p.MonedaPresupuesto}).");
        var tokens = SeleccionModelo.PresupuestoConservador(solicitud);
        ReglasRegistro.Requerir(tokens <= modelo.VentanaContexto,
            "El contexto y la salida solicitada exceden la ventana del modelo.");
        decimal cost=(tokens-solicitud.MaxTokensSalida)*modelo.PrecioEntrada!.Value*modelo.CotaMultiplicadorEntrada/modelo.UnidadPrecioTokens!.Value+solicitud.MaxTokensSalida*modelo.PrecioSalida!.Value/modelo.UnidadPrecioTokens.Value;
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"presupuesto:" + (execution.SolicitudId ?? execution.ConversacionId)},0))", ct);
        var ledger=await (from l in db.Set<LlamadaModelo>() join e in db.Set<Ejecucion>() on l.EjecucionId equals e.Id where (execution.SolicitudId != null ? e.SolicitudId == execution.SolicitudId : e.ConversacionId == conversation) select l).AsNoTracking().ToArrayAsync(ct);
        var usedTokens=ledger.Sum(l=>l.EstadoReserva=="LIQUIDADA"?(l.TokensEntrada??0)+(l.TokensSalida??0):Math.Max(l.TokensReservados??p.MaxTokensTotalesPorSolicitud,(l.TokensEntrada??0)+(l.TokensSalida??0)));
        var usedCost=ledger.Sum(l=>l.EstadoReserva=="LIQUIDADA"?l.CostoTotal??0:Math.Max(l.CostoReservado??p.PresupuestoMaximoPorSolicitud,l.CostoTotal??0));
        var herramientas = await (from i in db.Set<Nagaira.Office.Features.InvocacionesHerramientas.Domain.InvocacionHerramienta>()
            join e in db.Set<Ejecucion>() on i.EjecucionId equals e.Id
            where (execution.SolicitudId != null ? e.SolicitudId == execution.SolicitudId : e.ConversacionId == conversation) select i).AsNoTracking().ToArrayAsync(ct);
        usedCost += herramientas.Sum(i => i.CostoContabilizado);
        ReglasRegistro.Requerir(ledger.Count(l=>l.ErrorCodigo!="MODELO_NO_ENVIADO")<p.MaxLlamadasPorSolicitud&&usedTokens+tokens<=p.MaxTokensTotalesPorSolicitud&&usedCost+cost<=p.PresupuestoMaximoPorSolicitud,"La solicitud no tiene presupuesto disponible para reservar esta llamada.");
        await presupuestos.ReservarAsync(execution.Id, llamada.Id, true, cost, modelo.Moneda!, ct);
        llamada.ConfigurarOrquestacion(null, tokens, cost, "RESERVADA");
        db.Add(llamada);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }
    private async Task ReservarConversacionDirecta(LlamadaModelo llamada,
        SolicitudRouter solicitud, CandidatoModelo modelo, CancellationToken ct)
    {
        ReglasRegistro.Requerir(modelo.PrecioEntrada is >= 0 && modelo.PrecioSalida is >= 0
            && modelo.UnidadPrecioTokens is > 0 && !string.IsNullOrWhiteSpace(modelo.Moneda),
            "Configura los precios, su unidad y la moneda antes de reservar una llamada.");
        var tokens = SeleccionModelo.PresupuestoConservador(solicitud);
        var costo = (tokens - solicitud.MaxTokensSalida) * modelo.PrecioEntrada!.Value
            * modelo.CotaMultiplicadorEntrada / modelo.UnidadPrecioTokens!.Value
            + solicitud.MaxTokensSalida * modelo.PrecioSalida!.Value / modelo.UnidadPrecioTokens.Value;
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await presupuestos.ReservarAsync(llamada.EjecucionId, llamada.Id, true, costo, modelo.Moneda!, ct);
        llamada.ConfigurarOrquestacion(null, tokens, costo, "RESERVADA");
        db.Add(llamada);
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);
    }

    public static void Liquidar(LlamadaModelo llamada,ConsumoRouter consumo)
    {
        if(llamada.EstadoReserva is null)return;
        bool known=consumo.Entrada.HasValue&&consumo.Salida.HasValue&&consumo.Costo.HasValue;
        var state = known ? "LIQUIDADA" : "INCIERTA";
        llamada.ConfigurarOrquestacion(llamada.IdentificadorProveedor,llamada.TokensReservados,llamada.CostoReservado,state);
    }
}
