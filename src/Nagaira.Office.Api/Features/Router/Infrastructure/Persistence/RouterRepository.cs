using Nagaira.Office.Features.Orquestacion.Infrastructure;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;
using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Features.Router.Infrastructure.Persistence;

public sealed class RouterRepository(OfficeDbContext context, CatalogoRepository catalogo, TimeProvider reloj, PresupuestoOrquestacion presupuesto, RegistroRecuperacion? recuperacion = null) : IRouterRepository
{
    public async Task<ContextoRouter> CargarAsync(SolicitudRouter solicitud, CancellationToken cancellationToken)
    {
        ReglasRegistro.Requerir(solicitud.Credenciales is { Count: > 0 }, "Debe seleccionar credenciales.");
        var oficina = await context.Set<Oficina>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == solicitud.OficinaId, cancellationToken)
            ?? throw new DomainValidationException("Oficina no disponible.");
        var ejecucion = await context.Set<Ejecucion>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == solicitud.EjecucionId && item.OficinaId == oficina.Id, cancellationToken)
            ?? throw new DomainValidationException("Ejecuci\u00f3n no disponible en esta oficina.");
        var agente = await context.Set<Agente>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == ejecucion.AgenteId && item.OficinaId == oficina.Id, cancellationToken)
            ?? throw new DomainValidationException("Agente no disponible en esta oficina.");
        var politicaAgente = await ObtenerPoliticaAsync(agente.PoliticaEnrutamientoId, cancellationToken);
        var politicaOficina = politicaAgente is null
            ? await ObtenerPoliticaAsync(oficina.PoliticaEnrutamientoId, cancellationToken) : null;
        var credenciales = await CargarCredencialesAsync(solicitud, cancellationToken);
        var candidatos = await CargarModelosAsync(agente.Id, credenciales, cancellationToken);
        return new ContextoRouter(oficina.Id, ejecucion.Id, politicaAgente, politicaOficina, candidatos, agente.Instrucciones)
        {
            Intentos = await CargarIntentosAsync(solicitud, cancellationToken)
        };
    }

    private async Task<IReadOnlyList<IntentoPersistido>> CargarIntentosAsync(
        SolicitudRouter solicitud, CancellationToken ct)
    {
        if (solicitud.ClaveOperacion is null)
        {
            return [];
        }

        var llamadas = await context.Set<LlamadaModelo>().AsNoTracking()
            .Where(x => x.EjecucionId == solicitud.EjecucionId
                && x.ClaveOperacion == solicitud.ClaveOperacion)
            .OrderBy(x => x.NumeroIntento).ToArrayAsync(ct);
        var intentos = new List<IntentoPersistido>();
        foreach (var llamada in llamadas)
        {
            var resultado = new ResultadoGeneracion(EstadoGeneracion.Incierto,
                llamada.ErrorCodigo ?? "RESPUESTA_NO_CONFIRMADA",
                "El intento registrado no tiene una respuesta final verificable; no se reenviara.");
            string? texto = null;
            var reintentable = false;
            var evidencia = await context.Set<Artefacto>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.EjecucionId == llamada.EjecucionId
                    && x.Nombre == "respuesta-modelo:" + llamada.Id, ct);
            if (llamada.FechaHoraFin.HasValue && evidencia is not null)
            {
                ReglasRegistro.Requerir(evidencia.Ubicacion.StartsWith("json:", StringComparison.Ordinal)
                    && Nagaira.Office.Features.InvocacionesHerramientas.Domain.JsonOperacion.Hash(
                        evidencia.Ubicacion[5..]) == evidencia.HashContenido,
                    "La respuesta del intento no supera la verificacion de integridad.");
                var confirmacion = EvidenciaGeneracion.Leer(evidencia.Ubicacion[5..],
                    llamada.Estado, llamada.ErrorCodigo);
                resultado = confirmacion.Resultado;
                texto = confirmacion.Texto;
                reintentable = confirmacion.ReintentableSeguro;
            }

            int? maxTokensSalida = null;
            AdaptacionGeneracion? adaptacion = null;
            var entrada = await context.Set<Artefacto>().AsNoTracking()
                .SingleOrDefaultAsync(x => x.EjecucionId == llamada.EjecucionId
                    && x.Nombre == "entrada-modelo:" + llamada.Id, ct);
            if (entrada is not null)
            {
                ReglasRegistro.Requerir(entrada.Ubicacion.StartsWith("json:", StringComparison.Ordinal)
                    && Nagaira.Office.Features.InvocacionesHerramientas.Domain.JsonOperacion.Hash(
                        entrada.Ubicacion[5..]) == entrada.HashContenido,
                    "La entrada del intento no supera la verificacion de integridad.");
                using var documento = JsonDocument.Parse(entrada.Ubicacion[5..]);
                if (documento.RootElement.TryGetProperty("MaxTokensSalida", out var salida)
                    && salida.TryGetInt32(out var tokens) && tokens > 0) maxTokensSalida = tokens;
                if (documento.RootElement.TryGetProperty("adaptacion", out var estrategia)
                    && estrategia.ValueKind == JsonValueKind.Object)
                {
                    adaptacion = estrategia.Deserialize<AdaptacionGeneracion>();
                }
            }
            if (reintentable && llamada.EstadoReserva != "LIQUIDADA")
            {
                reintentable = false;
                resultado = resultado with
                {
                    Detalle = resultado.Detalle + " El consumo del intento sigue sin liquidar; requiere conciliacion antes de reintentar."
                };
            }
            intentos.Add(new(llamada.Id, llamada.ModeloId, llamada.NumeroIntento,
                texto, resultado, reintentable, llamada.ProveedorCredencialId)
            {
                MaxTokensSalida = maxTokensSalida,
                Adaptacion = adaptacion
            });
        }

        return intentos;
    }

    public async Task<ConexionProveedor> ObtenerConexionAsync(Guid oficinaId, Guid credencialId, CancellationToken cancellationToken)
    {
        var credencial = await context.Set<ProveedorCredencial>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == credencialId && item.OficinaId == oficinaId, cancellationToken);
        ReglasRegistro.Requerir(credencial is not null
            && await context.Set<Oficina>().AnyAsync(item => item.Id == oficinaId, cancellationToken),
            "Credencial no disponible en esta oficina.");
        var proveedor = await context.Set<Proveedor>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == credencial!.ProveedorId, cancellationToken)
            ?? throw new DomainValidationException("Proveedor no disponible.");
        return new ConexionProveedor(proveedor.Codigo.ToUpperInvariant(), proveedor.UrlBase, MapearCredencial(credencial!));
    }

    public async Task<Guid> IniciarAsync(SolicitudRouter solicitud, PoliticaRouter politica, CandidatoModelo modelo, int intento, CancellationToken cancellationToken)
    {
        var datos = new LlamadaModeloDatos(solicitud.OficinaId, solicitud.EjecucionId, modelo.Id,
            modelo.ProveedorId, modelo.Credencial.Id, politica.Id, politica.Estrategia, intento, "EN_CURSO", null,
            null, null, PrecioPorToken(modelo.PrecioEntrada, modelo.UnidadPrecioTokens),
            PrecioPorToken(modelo.PrecioSalida, modelo.UnidadPrecioTokens), modelo.Moneda, null, null);
        var llamada = LlamadaModelo.Crear(datos, reloj.GetUtcNow());
        llamada.IdentificarOperacion(solicitud.ClaveOperacion);
        try
        {
            await presupuesto.Iniciar(llamada, solicitud, modelo, cancellationToken);
            await RegistrarEntradaModelo(solicitud, llamada, modelo, cancellationToken);
        }
        catch (Exception ex) when (recuperacion is not null)
        {
            // No provider call is possible until this method successfully returns.
            var noEnviado = new ConsumoRouter(0, 0, 0)
            {
                Auditoria = JsonSerializer.Serialize(new { fase = "RESERVA", solicitud.ClaveOperacion,
                    causa = FallosPersistencia.Describir(ex) })
            };
            await recuperacion.GuardarAsync("modelo", llamada.Id,
                new ConfirmacionModelo("FALLIDA", "MODELO_NO_ENVIADO", noEnviado), CancellationToken.None);
            throw;
        }
        context.Entry(llamada).State = EntityState.Detached;
        return llamada.Id;
    }

    private async Task RegistrarEntradaModelo(SolicitudRouter solicitud, LlamadaModelo llamada,
        CandidatoModelo modelo, CancellationToken ct)
    {
        var ejecucion = await context.Set<Ejecucion>().AsNoTracking()
            .SingleAsync(x => x.Id == solicitud.EjecucionId, ct);
        var medicion = new ContadorTokens().Medir(solicitud);
        var contenido = JsonSerializer.Serialize(new
        {
            llamadaId = llamada.Id,
            solicitud.ClaveOperacion,
            llamada.NumeroIntento,
            modeloId = modelo.Id,
            proveedor = modelo.ProveedorCodigo,
            modelo = modelo.Identificador,
            credencialId = modelo.Credencial.Id,
            instrucciones = solicitud.Instrucciones,
            mensajes = solicitud.Mensajes ?? [new MensajeContexto("user", solicitud.Texto)],
            solicitud.MaxTokensSalida,
            adaptacion = solicitud.Adaptacion,
            solicitud.RequiereObjetoJson,
            funciones = solicitud.Funciones,
            configuracionRuntime = modelo.ConfiguracionRuntime,
            origenConfiguracion = modelo.OrigenConfiguracionRuntime,
            tarifa = new
            {
                modelo.PrecioEntrada, modelo.PrecioSalida, modelo.UnidadPrecioTokens, modelo.Moneda,
                modelo.MultiplicadorCacheLectura, modelo.MultiplicadorCacheEscritura, modelo.MaxEntradaTarifa
            },
            medicion
        });
        var evidencia = Artefacto.Crear(new(llamada.OficinaId, ejecucion.SolicitudId,
            ejecucion.TareaId, ejecucion.Id, "entrada-modelo:" + llamada.Id,
            "JSON", "json:" + contenido), reloj.GetUtcNow());
        evidencia.ConfigurarOrquestacion(
            Nagaira.Office.Features.InvocacionesHerramientas.Domain.JsonOperacion.Hash(contenido));
        context.Add(evidencia);
        await context.SaveChangesAsync(ct);
    }

    public async Task FinalizarAsync(Guid llamadaId, string estado, string? error, ConsumoRouter consumo, CancellationToken cancellationToken)
    {
        if (recuperacion is not null)
            await recuperacion.GuardarAsync("modelo", llamadaId, new ConfirmacionModelo(estado, error, consumo), CancellationToken.None);
        try { await ConfirmarAsync(llamadaId, estado, error, consumo, cancellationToken); }
        catch (OperationCanceledException ex) { throw new ConfirmacionPendienteException(ex); }
    }

    private async Task ConfirmarAsync(Guid llamadaId, string estado, string? error, ConsumoRouter consumo, CancellationToken cancellationToken)
    {
        context.ChangeTracker.Clear();
        await using var tx = await context.Database.BeginTransactionAsync(cancellationToken);
        await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock(hashtextextended({"llamada:" + llamadaId},0))", cancellationToken);
        var llamada = await context.Set<LlamadaModelo>().SingleAsync(item => item.Id == llamadaId, cancellationToken);
        if (llamada.FechaHoraFin.HasValue) return; // Commit acknowledgement may have been lost.
        var datos = new LlamadaModeloDatos(llamada.OficinaId, llamada.EjecucionId, llamada.ModeloId,
            llamada.ProveedorId, llamada.ProveedorCredencialId, llamada.PoliticaEnrutamientoId,
            llamada.MotivoSeleccion, llamada.NumeroIntento, estado, error, consumo.Entrada, consumo.Salida,
            llamada.CostoEntradaAplicado, llamada.CostoSalidaAplicado, llamada.Moneda, consumo.Costo, reloj.GetUtcNow());
        llamada.Actualizar(datos, reloj.GetUtcNow());
        if (error == "MODELO_NO_ENVIADO")
            llamada.IdentificarOperacion("no-enviada:" + llamada.Id); // Preserve the row; release only the unsent cycle key.
        llamada.ConfigurarOrquestacion(consumo.IdentificadorProveedor, llamada.TokensReservados, llamada.CostoReservado, llamada.EstadoReserva);
        PresupuestoOrquestacion.Liquidar(llamada, consumo);
        if (consumo.Auditoria is not null)
            context.Add(Nagaira.Office.Features.EventosEjecucion.Domain.Entities.EventoEjecucion.Crear(
                new(llamada.EjecucionId, "CONSUMO_MODELO", System.Text.Json.JsonSerializer.Serialize(new
                {
                    llamadaId, identificadorProveedor = consumo.IdentificadorProveedor,
                    detalle = System.Text.Json.JsonSerializer.Deserialize<System.Text.Json.JsonElement>(consumo.Auditoria)
                })), reloj.GetUtcNow()));
        if (consumo.TextoRespuesta is not null || consumo.ResultadoGeneracion is not null)
        {
            var ejecucion = await context.Set<Ejecucion>().AsNoTracking().SingleAsync(e => e.Id == llamada.EjecucionId, cancellationToken);
            var json = JsonSerializer.Serialize(new
            {
                texto = consumo.TextoRespuesta,
                resultadoGeneracion = consumo.ResultadoGeneracion,
                reintentableSeguro = consumo.ReintentableSeguro
            });
            var evidencia = Artefacto.Crear(new(llamada.OficinaId, ejecucion.SolicitudId, ejecucion.TareaId,
                ejecucion.Id, "respuesta-modelo:" + llamadaId, "JSON", "json:" + json), reloj.GetUtcNow());
            evidencia.ConfigurarOrquestacion(Nagaira.Office.Features.InvocacionesHerramientas.Domain.JsonOperacion.Hash(json));
            context.Add(evidencia);
        }
        await context.SaveChangesAsync(cancellationToken);
        await tx.CommitAsync(cancellationToken);
        context.ChangeTracker.Clear();
    }

    public Task<int> SincronizarAsync(ConexionProveedor conexion, IReadOnlyList<ModeloDescubierto> modelos, CancellationToken cancellationToken)
    {
        return catalogo.SincronizarAsync(conexion, modelos, cancellationToken);
    }

    private async Task<PoliticaRouter?> ObtenerPoliticaAsync(Guid? id, CancellationToken cancellationToken)
    {
        if (!id.HasValue)
        {
            return null;
        }
        var politica = await context.Set<PoliticaEnrutamiento>().AsNoTracking()
            .SingleOrDefaultAsync(item => item.Id == id, cancellationToken)
            ?? throw new DomainValidationException("La pol\u00edtica configurada no est\u00e1 activa.");
        return new PoliticaRouter(politica.Id, politica.Estrategia, politica.PermitirFallback, politica.IntentosMaximos);
    }

    private async Task<List<ProveedorCredencial>> CargarCredencialesAsync(SolicitudRouter solicitud, CancellationToken cancellationToken)
    {
        var ids = solicitud.Credenciales.Distinct().ToArray();
        var credenciales = await context.Set<ProveedorCredencial>().AsNoTracking()
            .Where(item => ids.Contains(item.Id) && item.OficinaId == solicitud.OficinaId && item.ProveedorId != null
                && (item.FechaExpiracion == null || item.FechaExpiracion > DateTimeOffset.UtcNow)).ToListAsync(cancellationToken);
        ReglasRegistro.Requerir(credenciales.Count == ids.Length, "Una credencial no est\u00e1 disponible en esta oficina.");
        return credenciales;
    }

    private async Task<IReadOnlyList<CandidatoModelo>> CargarModelosAsync(Guid agenteId, List<ProveedorCredencial> credenciales, CancellationToken cancellationToken)
    {
        var registros = await (from asignacion in context.Set<AgenteModelo>().AsNoTracking()
            join modelo in context.Set<Modelo>().AsNoTracking() on asignacion.ModeloId equals modelo.Id
            join proveedor in context.Set<Proveedor>().AsNoTracking() on modelo.ProveedorId equals proveedor.Id
            where asignacion.AgenteId == agenteId
            select new { asignacion, modelo, proveedor }).ToListAsync(cancellationToken);
        var ids = registros.Select(item => item.modelo.Id).ToArray();
        var capacidades = await (from relacion in context.Set<ModeloCapacidad>().AsNoTracking()
            join capacidad in context.Set<Capacidad>().AsNoTracking() on relacion.CapacidadId equals capacidad.Id
            where ids.Contains(relacion.ModeloId)
            select new { relacion.ModeloId, capacidad.Codigo }).ToListAsync(cancellationToken);
        return registros.Where(item => credenciales.Any(credencial => credencial.ProveedorId == item.proveedor.Id))
            .SelectMany(item => credenciales.Where(credencial => credencial.ProveedorId == item.proveedor.Id)
                .OrderBy(credencial => credencial.Id).Select(credencial => new CandidatoModelo(item.modelo.Id, item.proveedor.Id, item.proveedor.Codigo.ToUpperInvariant(),
                item.proveedor.UrlBase, item.modelo.Identificador, item.modelo.Activo && item.proveedor.Activo,
                item.asignacion.Activo, item.asignacion.Prioridad, item.asignacion.Predeterminado,
                capacidades.Where(capacidad => capacidad.ModeloId == item.modelo.Id).Select(capacidad => capacidad.Codigo).ToHashSet(StringComparer.Ordinal),
                item.modelo.MaxTokensSalida, item.modelo.CalidadEstimada, item.modelo.CostoEntrada, item.modelo.CostoSalida,
                item.modelo.Moneda, item.modelo.UnidadPrecioTokens,
                MapearCredencial(credencial), item.modelo.VentanaContexto)
                {
                    ConfiguracionRuntime = Nagaira.Office.Features.Modelos.Domain.ConfiguracionRuntimeModelo
                        .Leer(item.modelo.ConfiguracionRuntime)
                }))
            .ToArray();
    }

    private static CredencialRouter MapearCredencial(ProveedorCredencial credencial)
    {
        return new CredencialRouter(credencial.Id, credencial.OficinaId, credencial.ProveedorId ?? throw new DomainValidationException("La credencial no es de un proveedor IA."), credencial.SecretoReferencia);
    }

    private static decimal? PrecioPorToken(decimal? precio, long? unidad)
    {
        return unidad is > 0 ? precio / unidad : null;
    }
}
