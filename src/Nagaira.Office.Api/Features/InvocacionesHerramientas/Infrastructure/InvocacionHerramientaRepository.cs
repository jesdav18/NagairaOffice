using Nagaira.Office.Features.Presupuestos.Domain;
using Nagaira.Office.Features.Presupuestos.Infrastructure;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;

public sealed partial class InvocacionHerramientaRepository(OfficeDbContext db, TimeProvider reloj, RegistroRecuperacion? recuperacion = null,
    IAdmisionPresupuesto? admision = null)
    : IInvocacionHerramientaRepository
{
    private readonly IAdmisionPresupuesto presupuestos = admision
        ?? new PresupuestosRepository(db, new ExposicionPresupuesto(), reloj);

    private DateTimeOffset Ahora => reloj.GetUtcNow();

    public async Task<TurnoHerramienta> PrepararAsync(Guid oficina, SolicitarHerramienta pedido,
        IReadOnlyDictionary<string, IAdaptadorHerramienta> adaptadores, CancellationToken ct)
    {
        try
        {
            return await PrepararInternoAsync(oficina, pedido, adaptadores, ct);
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }

    private async Task<TurnoHerramienta> PrepararInternoAsync(Guid oficina, SolicitarHerramienta pedido,
        IReadOnlyDictionary<string, IAdaptadorHerramienta> adaptadores, CancellationToken ct)
    {
        ReglasRegistro.Texto(pedido.ClaveIdempotencia, nameof(pedido.ClaveIdempotencia));
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Bloquear(oficina, ct);
        var ejecucion = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x => x.Id == pedido.EjecucionId && x.OficinaId == oficina, ct);
        ReglasRegistro.Requerir(ejecucion.ConversacionId.HasValue, "La ejecucion necesita una conversacion con politica operativa.");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"orquestacion:" + ejecucion.ConversacionId},0))", ct);
        ejecucion = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x => x.Id == pedido.EjecucionId && x.OficinaId == oficina, ct);
        ReglasRegistro.Requerir(pedido.TokenProcesamiento is null || ejecucion.TokenArrendamiento == pedido.TokenProcesamiento
            && ejecucion.ArrendamientoHasta > Ahora, "El runtime perdio su turno de procesamiento.");
        var conversacion = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == ejecucion.ConversacionId, ct);
        var politica = await db.Set<PoliticaOrquestacion>().AsNoTracking().SingleAsync(x => x.Id == conversacion.PoliticaOrquestacionId, ct);
        ReglasRegistro.Requerir(politica.Activo, "La politica esta deshabilitada.");
        var existente = await db.Set<InvocacionHerramienta>().SingleOrDefaultAsync(x => x.OficinaId == oficina && x.ClaveIdempotencia == pedido.ClaveIdempotencia, ct);
        pedido = pedido with { Parametros = JsonOperacion.Canonico(pedido.Parametros),
            Recursos = pedido.Recursos.OrderBy(x => x.Rol, StringComparer.Ordinal).ThenBy(x => x.RecursoId).ToArray() };
        var pedidoJson = JsonOperacion.Canonico(JsonSerializer.Serialize(pedido));
        if (existente is not null)
        {
            var original = await db.Set<Artefacto>().SingleAsync(x => x.Id == existente.ParametrosArtefactoId, ct);
            ReglasRegistro.Requerir(original.Ubicacion == "json:" + pedidoJson, "La clave de idempotencia ya identifica otra operacion.");
            if (existente.Estado == "INCIERTA" && existente.ErrorCodigo == "ARRENDAMIENTO_VENCIDO"
                && existente.CostoReservado == 0)
            {
                var reanudable = await Contexto(ejecucion, pedido, ct);
                var reintentos = await db.Set<EventoEjecucion>().CountAsync(x => x.InvocacionHerramientaId == existente.Id
                    && x.Tipo == "HERRAMIENTA_REINTENTO", ct);
                if (reanudable.Hash == existente.HashOperacion && reanudable.Nivel != "PROHIBIDO"
                    && reanudable.Accion.ClaseEfecto == "LECTURA"
                    && adaptadores.TryGetValue(reanudable.Adaptador, out var seguro) && seguro.PermiteRepetirLectura
                    && reintentos < (politica.MaxReintentosSeguros ?? 0))
                {
                    existente.ReintentarLectura();
                    Auditar(existente, "HERRAMIENTA_REINTENTO");
                }
            }
            if (existente.Estado != "LISTA") return new(existente, null, null);
        }
        ReglasRegistro.Requerir(conversacion.Estado == "ACTIVA" && ejecucion.Estado == "EN_CURSO"
            && ejecucion.Activo && ejecucion.FechaHoraPausa is null, "La ejecucion esta pausada, cancelada o finalizada.");
        var contexto = await Contexto(ejecucion, pedido, ct);
        ReglasRegistro.Requerir(adaptadores.ContainsKey(contexto.Adaptador), "El adaptador configurado no esta instalado.");
        var cotizacion = adaptadores[contexto.Adaptador].Validar(contexto, politica.MonedaPresupuesto);
        if (existente is null && pedido.TokenProcesamiento.HasValue)
        {
            var previas = await db.Set<InvocacionHerramienta>().AsNoTracking()
                .Where(x => x.EjecucionId == ejecucion.Id && x.FechaFin != null)
                .OrderBy(x => x.Secuencia).ToArrayAsync(ct);
            var ids = previas.Where(x => x.ResultadoArtefactoId.HasValue).Select(x => x.ResultadoArtefactoId!.Value).ToArray();
            var resultados = await db.Set<Artefacto>().AsNoTracking().Where(x => ids.Contains(x.Id))
                .ToDictionaryAsync(x => x.Id, x => x.HashContenido, ct);
            var historial = previas.Select(x => new ObservacionOperacion(x.HashOperacion,
                x.ResultadoArtefactoId.HasValue ? resultados[x.ResultadoArtefactoId.Value] ?? x.ErrorCodigo ?? "" : x.ErrorCodigo ?? "",
                x.LeerResultado(), x.ErrorCodigo is "HTTP_429" or "HTTP_408"));
            if (RepeticionSinProgreso.Detectar(contexto.Hash, historial, politica.MaxReintentosSeguros ?? 2))
            {
                var ultima = previas.Last(x => x.HashOperacion == contexto.Hash);
                throw new DomainConflictException("Operacion repetida sin progreso: mismos parametros y fallo confirmado. Causa original: "
                    + (ultima.LeerMotivo() ?? ultima.ErrorCodigo));
            }
        }
        var invocacion = existente;
        if (invocacion is null)
        {
            var secuencia = (await db.Set<InvocacionHerramienta>().Where(x => x.EjecucionId == ejecucion.Id).MaxAsync(x => (long?)x.Secuencia, ct) ?? 0) + 1;
            var parametros = GuardarArtefacto(ejecucion, "Parametros de herramienta", pedidoJson);
            var configuracion = GuardarArtefacto(ejecucion, "Configuracion efectiva", contexto.Configuracion);
            invocacion = InvocacionHerramienta.Preparar(oficina, ejecucion.Id, pedido.AccionId, pedido.EntornoId,
                secuencia, pedido.ClaveIdempotencia, contexto.Hash, parametros.Id, configuracion.Id,
                contexto.Evidencia, contexto.Nivel, Ahora);
            db.Add(invocacion);
            foreach (var recurso in contexto.Recursos)
                db.Add(InvocacionHerramientaRecurso.Crear(oficina, invocacion.Id, recurso.Recurso.Id,
                    recurso.Uso.Rol, recurso.Recurso.Revision, recurso.Uso.ModoAcceso, JsonSerializer.Serialize(recurso.Autorizacion)));
            if (invocacion.Estado == "PENDIENTE_APROBACION")
            {
                var aprobacion = Aprobacion.Crear(new(oficina, ejecucion.TareaId, ejecucion.Id, ejecucion.AgenteId,
                    null, contexto.Accion.Nombre, "Autorizacion de una operacion concreta", "PENDIENTE", null), Ahora);
                aprobacion.VincularHerramienta(invocacion.Id, contexto.Hash, Ahora.AddSeconds(politica.TiempoMaximoProcesamientoSegundos));
                aprobacion.ConfigurarOrquestacion(ejecucion.SolicitudId, null, configuracion.Id,
                    "herramienta:" + invocacion.Id, pedidoJson);
                db.Add(aprobacion);
            }
            Auditar(invocacion, "HERRAMIENTA_PREPARADA");
        }
        else ReglasRegistro.Requerir(invocacion.HashOperacion == contexto.Hash, "La configuracion cambio. Requiere otra operacion y aprobacion.");
        Guid? token = null;
        if (invocacion.Estado == "LISTA")
        {
            ReglasRegistro.Requerir(contexto.Nivel != "PROHIBIDO", "Los permisos fueron revocados.");
            var aprobacion = await db.Set<Aprobacion>().SingleOrDefaultAsync(x => x.InvocacionHerramientaId == invocacion.Id, ct);
            if (contexto.Nivel == "REQUIERE_APROBACION") ReglasRegistro.Requerir(aprobacion is not null, "La operacion requiere nueva aprobacion.");
            if (aprobacion is not null)
            {
                ReglasRegistro.Requerir(aprobacion.Estado == "APROBADA" && aprobacion.HashOperacion == contexto.Hash
                    && aprobacion.FechaVencimiento > Ahora, "La aprobacion no autoriza esta operacion.");
                if (aprobacion.FechaConsumo is null) aprobacion.ConsumirHerramienta(contexto.Hash, Ahora);
            }
            await Reservar(ejecucion, politica, cotizacion, contexto, ct);
            await presupuestos.ReservarAsync(ejecucion.Id, invocacion.Id, false,
                cotizacion.CotaCosto, cotizacion.Moneda, ct);
            token = invocacion.Iniciar(Ahora, contexto.Accion.TimeoutSegundos, cotizacion.CotaCosto, cotizacion.Moneda);
            Auditar(invocacion, "HERRAMIENTA_INICIADA");
        }
        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (Exception ex) when (token.HasValue && recuperacion is not null && FallosPersistencia.EsTransitorio(ex))
        {
            // PrepararAsync has not returned: the caller cannot have started the adapter.
            await recuperacion.GuardarAsync("herramienta", invocacion.Id,
                new ConfirmacionHerramienta(oficina, token!.Value, null, "RESERVA_NO_CONFIRMADA"), CancellationToken.None);
            throw;
        }
        return new(invocacion, token.HasValue ? contexto : null, token);
    }

    private async Task Reservar(Ejecucion ejecucion, PoliticaOrquestacion politica, CotizacionHerramienta costo, ContextoHerramienta contexto, CancellationToken ct)
    {
        ReglasRegistro.Requerir(politica.MaxInvocacionesPorSolicitud is > 0 && politica.MaxHerramientasConcurrentes is > 0,
            "Configura los limites de herramientas antes de ejecutarlas.");
        ReglasRegistro.Requerir(costo.CotaCosto >= 0 && costo.Moneda == politica.MonedaPresupuesto, "La herramienta no tiene cota de costo compatible.");
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"presupuesto:" + (ejecucion.SolicitudId ?? ejecucion.ConversacionId)},0))", ct);
        var herramientas = await (from i in db.Set<InvocacionHerramienta>() join e in db.Set<Ejecucion>() on i.EjecucionId equals e.Id
            where (ejecucion.SolicitudId != null ? e.SolicitudId == ejecucion.SolicitudId : e.ConversacionId == ejecucion.ConversacionId) select i).AsNoTracking().ToArrayAsync(ct);
        var llamadas = await (from l in db.Set<LlamadaModelo>() join e in db.Set<Ejecucion>() on l.EjecucionId equals e.Id
            where (ejecucion.SolicitudId != null ? e.SolicitudId == ejecucion.SolicitudId : e.ConversacionId == ejecucion.ConversacionId) select l).AsNoTracking().ToArrayAsync(ct);
        var gasto = herramientas.Sum(i => i.CostoContabilizado) + llamadas.Sum(l => l.EstadoReserva == "LIQUIDADA"
            ? l.CostoTotal ?? 0 : Math.Max(l.CostoReservado ?? politica.PresupuestoMaximoPorSolicitud, l.CostoTotal ?? 0));
        ReglasRegistro.Requerir(herramientas.Count(i => i.FechaInicio.HasValue) < politica.MaxInvocacionesPorSolicitud
            && gasto + costo.CotaCosto <= politica.PresupuestoMaximoPorSolicitud, "Limite de invocaciones o presupuesto agotado.");
        foreach (var recurso in contexto.Recursos)
        {
            var ocupacion = await (from uso in db.Set<InvocacionHerramientaRecurso>()
                join i in db.Set<InvocacionHerramienta>() on uso.InvocacionId equals i.Id
                where uso.OficinaId == ejecucion.OficinaId && uso.RecursoId == recurso.Recurso.Id
                    && (i.Estado == "EN_CURSO" || i.Estado == "INCIERTA")
                    && (uso.ModoAcceso != "LECTURA" || recurso.Uso.ModoAcceso != "LECTURA")
                select new { i.Id, i.Estado }).OrderByDescending(x => x.Estado == "INCIERTA").FirstOrDefaultAsync(ct);
            if (ocupacion is not null)
            {
                var motivo = $"El recurso {recurso.Recurso.Id} esta ocupado por la invocacion {ocupacion.Id} ({ocupacion.Estado}). ";
                if (ocupacion.Estado == "INCIERTA")
                    throw new DomainConflictException(motivo + "Revisa el resultado de esa operacion antes de reintentar esta solicitud.");
                throw new HerramientaOcupadaException(motivo + "Esperando a que termine la operacion en curso.");
            }
        }
        var ocupadas = await db.Set<InvocacionHerramienta>().CountAsync(x => x.OficinaId == ejecucion.OficinaId
            && (x.Estado == "EN_CURSO" || x.Estado == "INCIERTA"), ct);
        if (ocupadas >= politica.MaxHerramientasConcurrentes)
        {
            var inciertas = await db.Set<InvocacionHerramienta>().CountAsync(x => x.OficinaId == ejecucion.OficinaId && x.Estado == "INCIERTA", ct);
            if (inciertas >= politica.MaxHerramientasConcurrentes)
                throw new DomainConflictException("La capacidad de herramientas esta retenida por operaciones sin confirmar. Revisa sus resultados antes de reintentar.");
            throw new HerramientaOcupadaException("Capacidad de herramientas ocupada temporalmente; esperando a las operaciones en curso.");
        }
    }

    public async Task<InvocacionHerramienta> FinalizarAsync(Guid oficina, Guid id, Guid token,
        ResultadoHerramienta? resultado, string? error, CancellationToken ct)
    {
        if (recuperacion is not null)
            await recuperacion.GuardarAsync("herramienta", id, new ConfirmacionHerramienta(oficina, token, resultado, error), CancellationToken.None);
        var invocacion = await ConfirmarResultadoAsync(oficina, id, token, resultado, error, ct);
        return invocacion;
    }

    private async Task<InvocacionHerramienta> ConfirmarResultadoAsync(Guid oficina, Guid id, Guid token,
        ResultadoHerramienta? resultado, string? error, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Bloquear(oficina, ct);
        var invocacion = await db.Set<InvocacionHerramienta>().SingleAsync(x => x.OficinaId == oficina && x.Id == id, ct);
        // A late, confirmed result may reconcile an expired lease with its original token.
        if (invocacion.TokenArrendamiento != token ||
            invocacion.Estado != "EN_CURSO" && !(invocacion.Estado == "INCIERTA" && invocacion.ErrorCodigo == "ARRENDAMIENTO_VENCIDO"))
            return invocacion;
        if (resultado is null && error == "RESERVA_NO_CONFIRMADA") invocacion.RestablecerReservaNoEjecutada(token);
        else if (resultado is null && error == "PROCESO_NO_INICIADO") invocacion.FallarSinIniciar(token, Ahora);
        else if (resultado is null) invocacion.MarcarIncierta(token, error ?? "RESULTADO_NO_CONFIRMADO", Ahora);
        else
        {
            var ejecucion = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x => x.Id == invocacion.EjecucionId, ct);
            var artefacto = GuardarArtefacto(ejecucion, "Resultado de herramienta", resultado.Json);
            invocacion.RegistrarResultado(token, artefacto.Id, resultado.Costo, resultado.IdentificadorExterno,
                resultado.Resultado, resultado.ErrorCodigo, resultado.Motivo, Ahora);
        }
        Auditar(invocacion, "HERRAMIENTA_" + invocacion.Estado);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return invocacion;
    }

    public async Task DecidirAsync(Guid oficina, Guid id, Guid usuario, bool aprobar, CancellationToken ct, string? motivo = null)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Bloquear(oficina, ct);
        var invocacion = await db.Set<InvocacionHerramienta>().SingleAsync(x => x.Id == id && x.OficinaId == oficina, ct);
        var aprobacion = await db.Set<Aprobacion>().SingleAsync(x => x.InvocacionHerramientaId == id && x.OficinaId == oficina, ct);
        var ejecucion = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(e => e.Id == invocacion.EjecucionId, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"orquestacion:" + ejecucion.ConversacionId},0))", ct);
        if (aprobacion.Estado == (aprobar ? "APROBADA" : "RECHAZADA") && aprobacion.UsuarioAprobadorId == usuario)
            return;
        var vigente = await db.Set<Ejecucion>().AnyAsync(e => e.Id == invocacion.EjecucionId
            && (e.Estado == "EN_CURSO" || e.Estado == "ESPERANDO_APROBACION") && db.Set<Conversacion>().Any(c => c.Id == e.ConversacionId && c.Estado == "ACTIVA"), ct);
        ReglasRegistro.Requerir(vigente, "La ejecucion no permite resolver esta autorizacion.");
        aprobacion.DecidirHerramienta(usuario, aprobar, Ahora, motivo);
        invocacion.Decidir(aprobar, Ahora);
        Auditar(invocacion, aprobar ? "HERRAMIENTA_APROBADA" : "HERRAMIENTA_RECHAZADA");
        await db.SaveChangesAsync(ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='PENDIENTE' WHERE "Id"={invocacion.EjecucionId} AND "Estado"='ESPERANDO_APROBACION'""", ct);
        await tx.CommitAsync(ct);
    }

    public async Task<SolicitarHerramienta> ReintentarAsync(Guid oficina, Guid id,
        IReadOnlyDictionary<string, IAdaptadorHerramienta> adaptadores, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Bloquear(oficina, ct);
        var invocacion = await db.Set<InvocacionHerramienta>().SingleAsync(x => x.Id == id && x.OficinaId == oficina, ct);
        var artefacto = await db.Set<Artefacto>().SingleAsync(x => x.Id == invocacion.ParametrosArtefactoId, ct);
        var pedido = JsonSerializer.Deserialize<SolicitarHerramienta>(artefacto.Ubicacion[5..])!;
        if (invocacion.Estado is "LISTA" or "EN_CURSO" or "COMPLETADA") return pedido;
        var ejecucion = await db.Set<Ejecucion>().SingleAsync(x => x.Id == invocacion.EjecucionId, ct);
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({"orquestacion:" + ejecucion.ConversacionId},0))", ct);
        await db.Entry(ejecucion).ReloadAsync(ct);
        var conversacion = await db.Set<Conversacion>().SingleAsync(x => x.Id == ejecucion.ConversacionId, ct);
        ReglasRegistro.Requerir(conversacion.Estado is "ACTIVA" or "BLOQUEADA" or "PAUSADA",
            "Una solicitud cancelada o aceptada no admite reintentos.");
        ReglasRegistro.Requerir(ejecucion.TokenArrendamiento is null,
            "La intervencion anterior todavia conserva su turno.");
        var politica = await db.Set<PoliticaOrquestacion>().AsNoTracking().SingleAsync(x => x.Id == conversacion.PoliticaOrquestacionId, ct);
        var contexto = await Contexto(ejecucion, pedido, ct);
        ReglasRegistro.Requerir(contexto.Hash == invocacion.HashOperacion && contexto.Nivel != "PROHIBIDO"
            && contexto.Accion.ClaseEfecto == "LECTURA" && adaptadores.TryGetValue(contexto.Adaptador, out var adaptador)
            && adaptador.PermiteRepetirLectura, "El adaptador no garantiza una repeticion segura de esta operacion.");
        var reintentos = await db.Set<EventoEjecucion>().CountAsync(x => x.InvocacionHerramientaId == id && x.Tipo == "HERRAMIENTA_REINTENTO", ct);
        ReglasRegistro.Requerir(politica.MaxReintentosSeguros.HasValue && reintentos < politica.MaxReintentosSeguros,
            "Se alcanzo el limite de reintentos seguros.");
        invocacion.ReintentarLectura();
        var pausada = conversacion.Estado == "PAUSADA";
        ejecucion.ProgramarReintentoSeguro(invocacion.Id, pausada, Ahora);
        if (ejecucion.TareaId.HasValue)
        {
            var tarea = await db.Set<Nagaira.Office.Features.Tareas.Domain.Entities.Tarea>()
                .SingleAsync(x => x.Id == ejecucion.TareaId, ct);
            tarea.RestaurarTrasResultadoConfirmado(pausada, Ahora);
        }

        if (conversacion.Estado == "BLOQUEADA")
        {
            conversacion.RestaurarTrasResultadoConfirmado(Ahora);
            if (conversacion.SolicitudId.HasValue)
            {
                var solicitud = await db.Set<Nagaira.Office.Features.Solicitudes.Domain.Entities.Solicitud>()
                    .SingleAsync(x => x.Id == conversacion.SolicitudId, ct);
                solicitud.RestaurarTrasResultadoConfirmado(Ahora);
            }
        }

        Auditar(invocacion, "HERRAMIENTA_REINTENTO");
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return pedido;
    }

    public async Task RecuperarAsync(Guid oficina, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Bloquear(oficina, ct);
        var ahora = Ahora;
        var vencidas = await db.Set<InvocacionHerramienta>().Where(x => x.OficinaId == oficina && x.Estado == "EN_CURSO" && x.ArrendamientoHasta <= ahora).ToArrayAsync(ct);
        foreach (var invocacion in vencidas)
        {
            invocacion.MarcarIncierta(invocacion.TokenArrendamiento, "ARRENDAMIENTO_VENCIDO", ahora, conservarToken: true);
            Auditar(invocacion, "HERRAMIENTA_INCIERTA");
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
    }

    public async Task<IReadOnlyList<InvocacionHerramienta>> ListarAsync(Guid oficina, Guid ejecucion, CancellationToken ct)
    {
        return await db.Set<InvocacionHerramienta>().AsNoTracking().Where(x => x.OficinaId == oficina && x.EjecucionId == ejecucion)
            .OrderBy(x => x.Secuencia).ToArrayAsync(ct);
    }

    private Task<int> Bloquear(Guid oficina, CancellationToken ct) => db.Database.ExecuteSqlInterpolatedAsync(
        $"SELECT pg_advisory_xact_lock(hashtextextended({"herramientas:" + oficina},0))", ct);

    private Artefacto GuardarArtefacto(Ejecucion ejecucion, string nombre, string json)
    {
        var artefacto = Artefacto.Crear(new(ejecucion.OficinaId, ejecucion.SolicitudId, ejecucion.TareaId,
            ejecucion.Id, nombre, "JSON", "json:" + JsonOperacion.Canonico(json)), Ahora);
        artefacto.ConfigurarOrquestacion(JsonOperacion.Hash(json));
        db.Add(artefacto);
        return artefacto;
    }

    private void Auditar(InvocacionHerramienta invocacion, string tipo)
    {
        var evento = EventoEjecucion.Crear(new(invocacion.EjecucionId, tipo,
            JsonSerializer.Serialize(new { invocacion.Id, invocacion.Estado, invocacion.HashOperacion, invocacion.ErrorCodigo })), Ahora);
        evento.VincularHerramienta(invocacion.Id, invocacion.Version);
        db.Add(evento);
    }
}
