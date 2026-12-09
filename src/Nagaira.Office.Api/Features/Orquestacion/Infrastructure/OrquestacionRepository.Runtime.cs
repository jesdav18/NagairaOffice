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
using Nagaira.Office.Features.Orquestacion.Domain;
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
        paso = paso with
        {
            LimiteProcesamientoAlcanzado = ciclo > (p.MaxCiclosPorEjecucion ?? p.MaxLlamadasPorSolicitud)
                || restantes <= 0
        };
        if (respuesta is not null)
        {
            var entradaPersistida = await db.Set<Mensaje>().AsNoTracking()
                .Where(x => x.EjecucionId == e.Id && x.ClaveOperacion == ClaveCiclo("entrada", e.Id, ciclo))
                .Select(x => x.Contenido).SingleOrDefaultAsync(ct);
            return paso with { EntradaPersistida = entradaPersistida };
        }
        var llamadas = await db.Set<LlamadaModelo>().AsNoTracking().Where(x => x.EjecucionId == e.Id
            && (x.ClaveOperacion == ClaveCiclo("modelo", e.Id, ciclo) || x.ClaveOperacion == null && ciclo == 1))
            .OrderByDescending(x => x.NumeroIntento).ToArrayAsync(ct);
        if (llamadas.Length > 0)
        {
            var claves = llamadas.Select(x => "respuesta-modelo:" + x.Id).ToArray();
            var evidencia = await db.Set<Artefacto>().AsNoTracking().Where(x => x.EjecucionId == e.Id
                && x.HashContenido != null && claves.Contains(x.Nombre)).OrderByDescending(x => x.FechaCreacion).FirstOrDefaultAsync(ct);
            if (evidencia is not null)
            {
                Exigir(evidencia.Ubicacion.StartsWith("json:", StringComparison.Ordinal)
                    && JsonOperacion.Hash(evidencia.Ubicacion[5..]) == evidencia.HashContenido,
                    "La respuesta confirmada no supera la verificacion de integridad.");
                using var documento = JsonDocument.Parse(evidencia.Ubicacion[5..]);
                if (documento.RootElement.TryGetProperty("resultadoGeneracion", out var resultado)
                    && resultado.ValueKind == JsonValueKind.Object)
                {
                    var generacion = resultado.Deserialize<ResultadoGeneracion>();
                    Exigir(generacion is not null && Enum.IsDefined(generacion.Estado),
                        "El resultado persistido del modelo no tiene un estado valido.");
                    if (generacion!.Estado != EstadoGeneracion.Completa)
                    {
                        return paso with { ResultadoGeneracion = generacion };
                    }
                }
                var texto = documento.RootElement.GetProperty("texto").GetString();
                Exigir(!string.IsNullOrWhiteSpace(texto), "La respuesta persistida del modelo esta vacia.");
                await GuardarRespuestaAsync(paso, texto!, ct);
                return await CargarPasoAsync(ejecucion, token, adaptadores, ct);
            }
            var ultima = llamadas[0];
            if (ultima.FechaHoraFin.HasValue && ultima.Estado == "INCOMPLETA")
            {
                return paso with
                {
                    ResultadoGeneracion = new(EstadoGeneracion.FalloDefinitivo,
                        ultima.ErrorCodigo ?? "GENERACION_NO_COMPLETADA",
                        "La llamada historica termino incompleta. Su motivo de terminacion no fue conservado; no se reintentara automaticamente.")
                };
            }
            await BloquearAsync(paso, "Existe una llamada sin respuesta persistida. No se reenviara.", true, ct);
            return null;
        }
        if (paso.LimiteProcesamientoAlcanzado)
        {
            await BloquearAsync(paso, "Se alcanzo el limite de ciclos o tiempo activo.", false, ct);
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
            LimiteIntentos: 1, TokenProcesamiento: token, ClaveOperacion: ClaveCiclo("modelo", e.Id, ciclo), RequiereObjetoJson: true) };
    }

    private async Task SuspenderRuntime(Ejecucion e, Conversacion c, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await Bloquear(c.Id, ct);
        var actual = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == c.Id, ct);
        var ejecucion = await db.Set<Ejecucion>().SingleAsync(x => x.Id == e.Id, ct);
        await db.Entry(ejecucion).ReloadAsync(ct);
        if (ejecucion.TokenArrendamiento != e.TokenArrendamiento
            || ejecucion.TokenArrendamiento is null)
        {
            return;
        }

        if (actual.Estado == "ACTIVA" && ejecucion.Estado == "EN_CURSO")
        {
            return;
        }

        var estado = cicloOrquestacion.EstadoTrasSuspension(actual.Estado, ejecucion.Estado);
        ejecucion.RecuperarIntervencion(e.TokenArrendamiento!.Value, estado, Ahora);
        await db.SaveChangesAsync(ct);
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
        await ConfirmarCheckpointSesion(e, mensaje, ct);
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
        if (tipo == "ERROR_RUNTIME")
        {
            var respuesta = await db.Set<Mensaje>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.EjecucionId == e.Id
                    && x.ClaveOperacion == ClaveCiclo("respuesta", e.Id, paso.Ciclo), ct);
            if (respuesta is not null)
            {
                await DescartarDecisionDurable(respuesta.Id, texto, ct);
            }

            texto = JsonSerializer.Serialize(new { error = texto, decisionAnteriorNoConfiable = paso.Respuesta }, Json);
        }
        var mensaje = await Mensaje(c, null, null, e.AgenteId, e.Id, e.TareaId, tipo, texto,
            $"observacion-runtime:{e.Id}:{paso.Ciclo}", ct);
        var formato = invocacion.HasValue || tipo == "ERROR_RUNTIME" ? "JSON" : "TEXTO";
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Mensajes" SET "InvocacionHerramientaId"={invocacion},"FormatoContenido"={formato} WHERE "Id"={mensaje.Id}""", ct);
        await ConfirmarCheckpointSesion(e, mensaje, ct);
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "CheckpointReferencia"={"mensaje:" + mensaje.Id} WHERE "Id"={e.Id}""", ct);
        await Evento(e, "CICLO_RUNTIME", $"Ciclo {paso.Ciclo}: {tipo}", ct);
        await tx.CommitAsync(ct);
    }

    public async Task ResultadoAsync(PasoRuntime paso, InvocacionHerramienta invocacion, CancellationToken ct)
    {
        Exigir(invocacion.EjecucionId == paso.EjecucionId && invocacion.OficinaId == paso.OficinaId,
            "Resultado fuera de la ejecucion.");
        var contenido = await ConstruirObservacionHerramienta(invocacion, ct);
        await ObservarAsync(paso, "RESULTADO_HERRAMIENTA", contenido, invocacion.Id, ct);
    }

    private async Task<string> ConstruirObservacionHerramienta(InvocacionHerramienta invocacion,
        CancellationToken ct)
    {
        var resultado = invocacion.ResultadoArtefactoId.HasValue
            ? await db.Set<Artefacto>().AsNoTracking().SingleAsync(x => x.Id == invocacion.ResultadoArtefactoId && x.OficinaId == invocacion.OficinaId, ct)
            : null;
        var parametros = await db.Set<Artefacto>().AsNoTracking().SingleAsync(x => x.Id == invocacion.ParametrosArtefactoId, ct);
        var pedido = JsonSerializer.Deserialize<Nagaira.Office.Features.InvocacionesHerramientas.Application.SolicitarHerramienta>(parametros.Ubicacion[5..])!;
        return JsonSerializer.Serialize(new
        {
            invocacionId = invocacion.Id, accionId = invocacion.AccionHerramientaId, entornoId = invocacion.EntornoId,
            parametrosEfectivos = JsonSerializer.Deserialize<JsonElement>(pedido.Parametros), recursos = pedido.Recursos,
            estadoTecnico = invocacion.Estado, resultadoFuncional = invocacion.LeerResultado().ToString(),
            artefactoId = resultado?.Id, error = invocacion.ErrorCodigo, motivo = invocacion.LeerMotivo(),
            datosNoConfiables = resultado?.Ubicacion.StartsWith("json:") == true
                ? JsonSerializer.Deserialize<JsonElement>(resultado.Ubicacion[5..]) : (JsonElement?)null
        }, Json);
    }

    public async Task EsperarCapacidadAsync(PasoRuntime paso, string motivo, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await EjecucionRuntime(paso, ct);
        await Bloquear(e.ConversacionId!.Value, ct);
        await ExigirTurno(e, ct);
        var clave = $"espera-capacidad:{e.Id}:{paso.Ciclo}";
        if (!await db.Set<Mensaje>().AnyAsync(m => m.EjecucionId == e.Id && m.ClaveOperacion == clave, ct))
        {
            var c = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == e.ConversacionId, ct);
            await Mensaje(c, null, null, e.AgenteId, e.Id, e.TareaId, "ESPERA_CAPACIDAD", motivo, clave, ct);
            await Evento(e, "ESPERA_CAPACIDAD", motivo, ct);
        }
        await tx.CommitAsync(ct);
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
        var actual = await db.Set<Ejecucion>().SingleAsync(x => x.Id == e.Id, ct);
        await db.Entry(actual).ReloadAsync(ct);
        actual.RecuperarIntervencion(paso.Token, estado, Ahora);
        await db.SaveChangesAsync(ct);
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

    private async Task<string> ConservarCausaRuntime(Guid ejecucion, string motivo, CancellationToken ct)
    {
        var observacion = await db.Set<Mensaje>().AsNoTracking()
            .Where(m => m.EjecucionId == ejecucion && m.ClaveOperacion != null
                && m.ClaveOperacion.StartsWith("observacion-runtime:"))
            .OrderByDescending(m => m.Secuencia).FirstOrDefaultAsync(ct);
        if (observacion?.Tipo != "ERROR_RUNTIME") return motivo;
        string? causa;
        try
        {
            using var documento = JsonDocument.Parse(observacion.Contenido);
            causa = documento.RootElement.TryGetProperty("error", out var error) ? error.GetString() : null;
        }
        catch (JsonException)
        {
            causa = observacion.Contenido;
        }
        return string.IsNullOrWhiteSpace(causa) || motivo.Contains(causa, StringComparison.Ordinal)
            ? motivo : motivo + " Causa previa sin resolver: " + causa;
    }

    public async Task BloquearAsync(PasoRuntime paso, string motivo, bool incierto, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var e = await EjecucionRuntime(paso, ct);
        await Bloquear(e.ConversacionId!.Value, ct);
        await ExigirTurno(e, ct);
        var c = await db.Set<Conversacion>().AsNoTracking().SingleAsync(x => x.Id == e.ConversacionId, ct);
        var estado = c.Estado == "CANCELADA" ? "CANCELADA" : c.Estado == "PAUSADA" ? "PAUSADA" : incierto ? "INCIERTA" : "BLOQUEADA";
        var actual = await db.Set<Ejecucion>().SingleAsync(x => x.Id == e.Id, ct);
        await db.Entry(actual).ReloadAsync(ct);
        actual.RecuperarIntervencion(paso.Token, estado, Ahora);
        await db.SaveChangesAsync(ct);


        if (motivo.Contains("limite", StringComparison.OrdinalIgnoreCase))
        {
            var errores = await db.Set<InvocacionHerramienta>().AsNoTracking()
                .Where(x => x.EjecucionId == e.Id && x.ErrorCodigo != null)
                .OrderByDescending(x => x.Secuencia).ToArrayAsync(ct);
            var causa = errores.FirstOrDefault();
            if (causa is not null) motivo += " Ultimo fallo de herramienta: " + (causa.LeerMotivo() ?? causa.ErrorCodigo);
            var espera = await db.Set<Mensaje>().AsNoTracking().Where(m => m.EjecucionId == e.Id && m.Tipo == "ESPERA_CAPACIDAD")
                .OrderByDescending(m => m.Secuencia).Select(m => m.Contenido).FirstOrDefaultAsync(ct);
            if (espera is not null) motivo += " Motivo de espera: " + espera;
        }
        motivo = await ConservarCausaRuntime(e.Id, motivo, ct);
        if (estado is "BLOQUEADA" or "CANCELADA")
        {
            await DescartarDecisionesEjecucion(e.Id, motivo, ct);
        }

        await Evento(e, estado == "PAUSADA" ? "PAUSA" : "FIN", motivo, ct);
        if (c.Estado == "ACTIVA")
        {
            await PropagarIncidencia(c, e, motivo, ct);
        }
        await tx.CommitAsync(ct);
    }
}
