using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.AgentRuntime.Application;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Infrastructure;

public sealed partial class OrquestacionRepository
{
    private static string ClaveCiclo(string tipo, Guid ejecucion, int ciclo)
    {
        return ciclo == 1 && tipo is "entrada" or "respuesta"
            ? $"{tipo}:{ejecucion}" : $"{tipo}:{ejecucion}:{ciclo}";
    }

    private async Task<int> CicloActual(Guid ejecucion, CancellationToken ct)
    {
        return 1 + await db.Set<Mensaje>().CountAsync(x => x.EjecucionId == ejecucion
            && x.ClaveOperacion != null && x.ClaveOperacion.StartsWith("observacion-runtime:"), ct);
    }

    public async Task<PasoRuntime?> CargarPasoAsync(Guid ejecucion, Guid token,
        IReadOnlyCollection<string> adaptadores, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var e = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x => x.Id == ejecucion, ct);
        if (e.TokenArrendamiento != token) return null;
        var c = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == e.ConversacionId, ct);
        if (c.Estado != "ACTIVA" || e.Estado != "EN_CURSO")
        {
            await SuspenderRuntime(e, c, ct);
            return null;
        }
        await ExigirTurno(e, ct);
        await UsuarioActivo(c.OficinaId, c.UsuarioCreadorId!.Value, ct);
        await Permiso(c.OficinaId, e.AgenteId, e.Tipo switch
        {
            "COORDINACION" => "ORQUESTAR", "TAREA" => "EJECUTAR_TAREA", "REVISION" => "REVISAR", _ => "COMUNICAR"
        }, ct);
        var p = await Politica(c.PoliticaOrquestacionId, ct);
        var oficina = await db.Oficinas.AsNoTracking().SingleAsync(x => x.Id == e.OficinaId, ct);
        var vigente = await Politica(oficina.PoliticaOrquestacionId, ct);
        Exigir(p.Activo && vigente.Activo, "La politica de orquestacion esta deshabilitada.");
        var ciclo = await CicloActual(e.Id, ct);
        var correcciones = await db.Set<Mensaje>().CountAsync(x => x.EjecucionId == e.Id && x.Tipo == "ERROR_RUNTIME", ct);
        var respuesta = await db.Set<Mensaje>().AsNoTracking().SingleOrDefaultAsync(x => x.EjecucionId == e.Id
            && x.ClaveOperacion == ClaveCiclo("respuesta", e.Id, ciclo), ct);
        var restantes = p.TiempoMaximoProcesamientoSegundos - await SegundosActivos(c.Id, ct);
        var paso = new PasoRuntime(c.OficinaId, e.Id, token, ciclo, p.MaxCorreccionesPorTarea,
            correcciones, null, respuesta?.Contenido, restantes);
        if (ciclo > (p.MaxCiclosPorEjecucion ?? p.MaxLlamadasPorSolicitud)
            || restantes <= 0)
        {
            await BloquearAsync(paso, "Se alcanzo el limite de ciclos o tiempo activo.", false, ct);
            return null;
        }
        if (respuesta is not null)
        {
            var entradaPersistida = await db.Set<Mensaje>().AsNoTracking()
                .Where(x => x.EjecucionId == e.Id && x.ClaveOperacion == ClaveCiclo("entrada", e.Id, ciclo))
                .Select(x => x.Contenido).SingleOrDefaultAsync(ct);
            return paso with { EntradaPersistida = entradaPersistida };
        }
        if (await db.Set<LlamadaModelo>().AnyAsync(x => x.EjecucionId == e.Id
            && (x.ClaveOperacion == ClaveCiclo("modelo", e.Id, ciclo) || x.ClaveOperacion == null && ciclo == 1), ct))
        {
            await BloquearAsync(paso, "Existe una llamada sin respuesta persistida. No se reenviara.", true, ct);
            return null;
        }
        var herramientas = await CatalogoRuntime(e.OficinaId, e.AgenteId, e.EntornoEjecucionId, adaptadores, ct);
        var entrada = await PrepararEntrada(c, e, ciclo, herramientas, adaptadores, ct);
        var credenciales = await db.Set<ProveedorCredencial>().AsNoTracking()
            .Where(x => x.OficinaId == e.OficinaId && x.Activo && x.ProveedorId != null
                && (x.FechaExpiracion == null || x.FechaExpiracion > DateTimeOffset.UtcNow))
            .Select(x => x.Id).ToArrayAsync(ct);
        return paso with { Solicitud = new SolicitudRouter(c.OficinaId, e.Id, entrada,
            p.MaxTokensSalidaPorLlamada, ["TEXTO"], credenciales, Protocolo,
            LimiteIntentos: 1, TokenProcesamiento: token, ClaveOperacion: ClaveCiclo("modelo", e.Id, ciclo)) };
    }

    private async Task SuspenderRuntime(Ejecucion e, Conversacion c, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Bloquear(c.Id, ct);
        var actual = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == c.Id, ct);
        if (actual.Estado == "ACTIVA" && e.Estado == "EN_CURSO") return;
        var estado = actual.Estado == "CANCELADA" ? "CANCELADA" : actual.Estado == "ACTIVA" ? "PENDIENTE" : "PAUSADA";
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"={estado},"TokenArrendamiento"=NULL,"ArrendamientoHasta"=NULL WHERE "Id"={e.Id} AND "TokenArrendamiento"={e.TokenArrendamiento}""", ct);
        await Evento(e, estado == "PAUSADA" ? "PAUSA" : "FIN", estado, ct);
        await tx.CommitAsync(ct);
    }

    public async Task GuardarRespuestaAsync(PasoRuntime paso, string respuesta, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await EjecucionRuntime(paso, ct);
        await Bloquear(e.ConversacionId!.Value, ct);
        await ExigirTurno(e, ct);
        var c = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == e.ConversacionId, ct);
        var mensaje = await Mensaje(c, e.AgenteId, null, null, e.Id, e.TareaId, "RESPUESTA",
            respuesta, ClaveCiclo("respuesta", e.Id, paso.Ciclo), ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "CheckpointReferencia"={"mensaje:" + mensaje.Id},"VersionProtocolo"=1 WHERE "Id"={e.Id}""", ct);
        await tx.CommitAsync(ct);
    }

    private async Task<Ejecucion> EjecucionRuntime(PasoRuntime paso, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var e = await db.Set<Ejecucion>().AsNoTracking().SingleAsync(x => x.Id == paso.EjecucionId, ct);
        Exigir(e.TokenArrendamiento == paso.Token, "El runtime perdio su turno.");
        return e;
    }

    public async Task ObservarAsync(PasoRuntime paso, string tipo, string texto, Guid? invocacion, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await EjecucionRuntime(paso, ct);
        await Bloquear(e.ConversacionId!.Value, ct);
        await ExigirTurno(e, ct);
        var c = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == e.ConversacionId, ct);
        var mensaje = await Mensaje(c, null, null, e.AgenteId, e.Id, e.TareaId, tipo, texto,
            $"observacion-runtime:{e.Id}:{paso.Ciclo}", ct);
        var formato = invocacion.HasValue ? "JSON" : "TEXTO";
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Mensajes" SET "InvocacionHerramientaId"={invocacion},"FormatoContenido"={formato} WHERE "Id"={mensaje.Id}""", ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "CheckpointReferencia"={"mensaje:" + mensaje.Id} WHERE "Id"={e.Id}""", ct);
        await Evento(e, "CICLO_RUNTIME", $"Ciclo {paso.Ciclo}: {tipo}", ct);
        await tx.CommitAsync(ct);
    }

    public async Task ResultadoAsync(PasoRuntime paso, InvocacionHerramienta invocacion, CancellationToken ct)
    {
        Exigir(invocacion.EjecucionId == paso.EjecucionId && invocacion.OficinaId == paso.OficinaId,
            "Resultado fuera de la ejecucion.");
        var resultado = invocacion.ResultadoArtefactoId.HasValue
            ? await db.Set<Artefacto>().AsNoTracking().SingleAsync(x => x.Id == invocacion.ResultadoArtefactoId && x.OficinaId == paso.OficinaId, ct)
            : null;
        await ObservarAsync(paso, invocacion.Estado == "COMPLETADA" ? "RESULTADO_HERRAMIENTA" : "ERROR_RUNTIME", JsonSerializer.Serialize(new
        {
            invocacionId = invocacion.Id, estado = invocacion.Estado,
            artefactoId = resultado?.Id, error = invocacion.ErrorCodigo,
            datosNoConfiables = resultado?.Ubicacion.StartsWith("json:") == true ? resultado.Ubicacion[5..] : null
        }, Json), invocacion.Id, ct);
    }

    public async Task EsperarAsync(PasoRuntime paso, Guid invocacion, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await EjecucionRuntime(paso, ct);
        await Bloquear(e.ConversacionId!.Value, ct);
        await ExigirTurno(e, ct);
        var c = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == e.ConversacionId, ct);
        var i = await db.Set<InvocacionHerramienta>().AsNoTracking().SingleAsync(x => x.Id == invocacion && x.EjecucionId == e.Id, ct);
        var estado = c.Estado == "CANCELADA" ? "CANCELADA" : c.Estado == "PAUSADA" ? "PAUSADA"
            : i.Estado == "PENDIENTE_APROBACION" ? "ESPERANDO_APROBACION" : "PENDIENTE";
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"={estado},"TokenArrendamiento"=NULL,"ArrendamientoHasta"=NULL WHERE "Id"={e.Id}""", ct);
        await Evento(e, "PAUSA", "Autorizacion de herramienta pendiente.", ct);
        await tx.CommitAsync(ct);
    }

    public async Task FinalizarAsync(PasoRuntime paso, CancellationToken ct)
    {
        var e = await EjecucionRuntime(paso, ct);
        var c = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == e.ConversacionId, ct);
        var respuesta = await db.Set<Mensaje>().AsNoTracking().SingleAsync(x => x.EjecucionId == e.Id
            && x.ClaveOperacion == ClaveCiclo("respuesta", e.Id, paso.Ciclo), ct);
        await AplicarRespuesta(c, e, respuesta, ct);
    }

    public async Task BloquearAsync(PasoRuntime paso, string motivo, bool incierto, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await EjecucionRuntime(paso, ct);
        await Bloquear(e.ConversacionId!.Value, ct);
        await ExigirTurno(e, ct);
        var c = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == e.ConversacionId, ct);
        var estado = c.Estado == "CANCELADA" ? "CANCELADA" : c.Estado == "PAUSADA" ? "PAUSADA" : incierto ? "INCIERTA" : "BLOQUEADA";
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"={estado},"TokenArrendamiento"=NULL,"ArrendamientoHasta"=NULL WHERE "Id"={e.Id}""", ct);
        await Evento(e, estado == "PAUSADA" ? "PAUSA" : "FIN", motivo, ct);
        if (c.Estado == "ACTIVA") await BloquearConversacion(c, motivo, ct);
        await tx.CommitAsync(ct);
    }
}
