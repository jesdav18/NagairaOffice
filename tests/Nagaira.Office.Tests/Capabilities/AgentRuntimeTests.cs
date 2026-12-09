using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using Nagaira.Office.Tests.Router;
using Nagaira.Office.Features.AgentRuntime.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class AgentRuntimeTests
{
    [OrchestrationPostgresFact]
    public async Task FalloConfirmadoSeConservaYRepeticionBloqueaSinEjecutarDeNuevo()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        var adapter = new Mock<IAdaptadorHerramienta>();
        adapter.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adapter.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), "USD")).Returns(new CotizacionHerramienta(0, "USD"));
        adapter.Setup(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResultadoHerramienta("""{"error":"archivo ausente"}""", 0,
                Resultado: ResultadoFuncional.FalloRecuperable, ErrorCodigo: "AUSENTE", Motivo: "archivo ausente"));
        var runtime = new Nagaira.Office.Features.AgentRuntime.Application.RuntimeAgentes(f.Router.Object,
            new MotorHerramientas(new InvocacionHerramientaRepository(f.Db, TimeProvider.System), [adapter.Object]));
        var repo = new Nagaira.Office.Features.Orquestacion.Infrastructure.OrquestacionRepository(f.Db,
            new Nagaira.Office.Features.Shared.Domain.IntegridadGrafoTareas(
                new Nagaira.Office.Features.Shared.Infrastructure.IntegridadRepository(f.Db)),
            Microsoft.Extensions.Options.Options.Create(new Nagaira.Office.Features.CatalogoGrafico.Application.CatalogoOptions()),
            TimeProvider.System, runtime);
        Respuestas(f, (r, n) => Task.FromResult(Decision(pedido)));
        Assert.True(await repo.Procesar(default));
        f.Db.ChangeTracker.Clear();
        var invocaciones = await f.Db.Set<InvocacionHerramienta>().ToArrayAsync();
        Assert.Equal(2, invocaciones.Length);
        Assert.All(invocaciones, i =>
        {
            Assert.Equal("FALLIDA", i.Estado);
            Assert.Equal(ResultadoFuncional.FalloRecuperable, i.LeerResultado());
            Assert.Equal("LIQUIDADA", i.EstadoReserva);
            Assert.NotNull(i.ResultadoArtefactoId);
        });
        Assert.Equal(3, f.Calls);
        var execution = await f.Db.Set<Ejecucion>().SingleAsync();
        Assert.Equal("BLOQUEADA", execution.Estado);
        Assert.NotNull(execution.FechaHoraFin);
        var bloqueo = await f.Db.Set<Mensaje>().SingleAsync(x => x.Tipo == "BLOQUEO");
        Assert.Contains("archivo ausente", bloqueo.Contenido);
        Assert.Contains("sin progreso", bloqueo.Contenido);
    }

    [Fact]
    public void HerramientaExigeContratoYEntregaEsDistinta()
    {
        Assert.Null(DecisionRuntime.Leer("{\"accion\":\"entregar\",\"texto\":\"resultado\"}"));
        Assert.Throws<DomainValidationException>(() => DecisionRuntime.Leer("{\"accion\":\"herramienta\",\"parametros\":{},\"recursos\":[]}"));
        Assert.Throws<JsonException>(() => DecisionRuntime.Leer("{\"accion\":\"herramienta\",\"campoOculto\":1}"));
    }

    private static string Decision(SolicitarHerramienta pedido) => JsonSerializer.Serialize(new
    {
        accion = "herramienta", accionId = pedido.AccionId, entornoId = pedido.EntornoId,
        parametros = new { }, recursos = pedido.Recursos
    }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static async Task<SolicitarHerramienta> Preparar(OrquestacionPostgresTests.Scope f, string nivel)
    {
        var pedido = await ToolEngineTests.Preparar(f, nivel);
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='PENDIENTE' WHERE "Id"={pedido.EjecucionId}""");
        return pedido;
    }

    private static void Respuestas(OrquestacionPostgresTests.Scope f, Func<SolicitudRouter, int, Task<string>> responder)
    {
        f.Router.Setup(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()))
            .Returns(async (SolicitudRouter r, CancellationToken ct) => new ResultadoRouter(true, null, null,
                await responder(r, Interlocked.Increment(ref f.Calls)), null, 1));
    }

    [OrchestrationPostgresFact]
    public async Task CoordinadorDescubreRecursosDelegablesSinRecibirAccesoDirecto()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        var assignment = await f.Db.Set<Nagaira.Office.Features.AgentesHerramientas.Domain.Entities.AgenteHerramienta>().SingleAsync();
        assignment.DarDeBaja(DateTimeOffset.UtcNow);
        f.Db.Add(Nagaira.Office.Features.AgentesHerramientas.Domain.Entities.AgenteHerramienta.Crear(new(f.Office, f.Member, assignment.HerramientaId), DateTimeOffset.UtcNow));
        var action = await f.Db.Set<Nagaira.Office.Features.AccionesHerramientas.Domain.AccionHerramienta>().SingleAsync();
        var grant = Nagaira.Office.Features.AgentesPermisos.Domain.Entities.AgentePermiso.Crear(new(f.Member, action.PermisoRequeridoId, "PERMITIDO", f.Office), DateTimeOffset.UtcNow);
        grant.ConfigurarAlcance(f.Office, action.HerramientaId, action.Id, pedido.Recursos[0].RecursoId, null, "{}", null, null, true, grant.Version);
        f.Db.Add(grant); await f.Db.SaveChangesAsync();
        f.Respond(r =>
        {
            using var input = JsonDocument.Parse(r.Texto);
            var root = input.RootElement;
            if(root.GetProperty("tipo").GetString() == "COORDINACION")
            {
                Assert.Empty(root.GetProperty("herramientas").EnumerateArray());
                var delegated = Assert.Single(root.GetProperty("capacidadesDelegables").EnumerateArray());
                Assert.Equal(f.Member, delegated.GetProperty("agenteId").GetGuid());
                Assert.Contains(pedido.Recursos[0].RecursoId.ToString(), delegated.ToString());
                Assert.DoesNotContain("artefacto:", delegated.ToString());
                Assert.DoesNotContain("documento real", delegated.ToString());
                return Task.FromResult(new Nagaira.Office.Features.Orquestacion.Domain.DecisionAgente("delegar", f.Member, Texto: "Revisar el documento disponible", Criterios: "Explicar su contenido"));
            }
            Assert.Empty(root.GetProperty("capacidadesDelegables").EnumerateArray());
            Assert.Contains(pedido.AccionId.ToString(), root.GetProperty("herramientas").ToString());
            return Task.FromResult(new Nagaira.Office.Features.Orquestacion.Domain.DecisionAgente("entregar", Texto: "Resultado de prueba"));
        });
        Assert.True(await f.Repo.Procesar(default));
        Assert.Equal(f.Member, (await f.Db.Set<Nagaira.Office.Features.Tareas.Domain.Entities.Tarea>().AsNoTracking().SingleAsync()).AgenteId);
        Assert.True(await f.Repo.Procesar(default));
        Assert.Equal(2, f.Calls);
        Assert.False(await f.Db.Set<Nagaira.Office.Features.AgentesHerramientas.Domain.Entities.AgenteHerramienta>().AnyAsync(x => x.AgenteId == f.Coordinator));
    }

    [OrchestrationPostgresFact]
    public async Task EntornoInventadoSeCorrigeSinBloquearNiDuplicarLaHerramienta()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        Respuestas(f, (r, n) =>
        {
            if(n == 1) return Task.FromResult(Decision(pedido with { EntornoId = Guid.NewGuid() }));
            if(n == 2)
            {
                Assert.Contains("ERROR_RUNTIME", r.Texto);
                Assert.Contains("Entorno no disponible", r.Texto);
                return Task.FromResult(Decision(pedido));
            }
            Assert.Contains("documento real", r.Texto);
            return Task.FromResult("{\"accion\":\"entregar\",\"texto\":\"Lectura confirmada\"}");
        });
        Assert.True(await f.Repo.Procesar(default));
        Assert.Equal(3, f.Calls);
        Assert.Single(await f.Db.Set<InvocacionHerramienta>().ToArrayAsync());
        Assert.Equal("EN_REVISION", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
    }

    [OrchestrationPostgresFact]
    public async Task HerramientaRealContinuaMismaEjecucionHastaAceptacion()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        Respuestas(f, (r, n) =>
        {
            Assert.NotNull(r.ClaveOperacion);
            if (n == 1)
            {
                Assert.Contains(pedido.AccionId.ToString(), r.Texto);
                Assert.DoesNotContain("Localizador", r.Texto);
                return Task.FromResult("""{"accion":"herramienta","referencia":"h1","parametros":{}}""");
            }
            Assert.Contains("documento real", r.Texto);
            using var contexto = JsonDocument.Parse(r.Texto);
            var observacion = contexto.RootElement.GetProperty("mensajes").EnumerateArray()
                .Single(x => x.GetProperty("tipo").GetString() == "RESULTADO_HERRAMIENTA").GetProperty("contenido");
            Assert.Equal("JSON", contexto.RootElement.GetProperty("formatoRespuesta").GetString());
            Assert.Equal(19, contexto.RootElement.GetProperty("limitesRestantes").GetProperty("invocacionesEnSolicitud").GetInt32());
            Assert.Equal(pedido.AccionId, observacion.GetProperty("accionId").GetGuid());
            Assert.Equal(JsonValueKind.Object, observacion.GetProperty("parametrosEfectivos").ValueKind);
            Assert.Equal(JsonValueKind.Object, observacion.GetProperty("datosNoConfiables").ValueKind);
            Assert.Equal("Exito", observacion.GetProperty("resultadoFuncional").GetString());
            return Task.FromResult("{\"accion\":\"entregar\",\"texto\":\"Documento leido y verificado\"}");
        });
        Assert.True(await f.Repo.Procesar(default));
        f.Db.ChangeTracker.Clear();
        Assert.Equal(2, f.Calls);
        Assert.Equal("COMPLETADA", (await f.Db.Set<Ejecucion>().SingleAsync()).Estado);
        Assert.Equal("COMPLETADA", (await f.Db.Set<InvocacionHerramienta>().SingleAsync()).Estado);
        Assert.Equal("EN_REVISION", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
        var aprobacion = await f.Db.Set<Aprobacion>().SingleAsync(x => x.Accion == "ACEPTAR_SOLICITUD");
        await f.Repo.Aprobar(f.Office, f.User, aprobacion.Id, new(true, "Verificado"), default);
        Assert.Equal("ACEPTADA", (await f.Db.Set<Solicitud>().AsNoTracking().SingleAsync()).Estado);
        Assert.False(await f.Repo.Procesar(default));
    }

    [OrchestrationPostgresFact]
    public async Task AprobacionReanudaSinRepetirModeloNiHerramienta()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "REQUIERE_APROBACION");
        Respuestas(f, (r, n) => Task.FromResult(n == 1 ? Decision(pedido) : "{\"accion\":\"entregar\",\"texto\":\"Leido\"}"));
        await f.Repo.Procesar(default);
        f.Db.ChangeTracker.Clear();
        Assert.Equal("ESPERANDO_APROBACION", (await f.Db.Set<Ejecucion>().SingleAsync()).Estado);
        Assert.False(await f.Repo.Procesar(default));
        var invocacion = await f.Db.Set<InvocacionHerramienta>().SingleAsync();
        await new MotorHerramientas(new InvocacionHerramientaRepository(f.Db, TimeProvider.System), [new LecturaArtefactosAdaptador(f.Db)])
            .DecidirAsync(f.Office, invocacion.Id, f.User, true, default);
        await new MotorHerramientas(new InvocacionHerramientaRepository(f.Db, TimeProvider.System), [new LecturaArtefactosAdaptador(f.Db)])
            .DecidirAsync(f.Office, invocacion.Id, f.User, true, default);
        Assert.True(await f.Repo.Procesar(default));
        Assert.Equal(2, f.Calls);
        Assert.Equal(1, await f.Db.Set<InvocacionHerramienta>().CountAsync());
        Assert.Equal("COMPLETADA", (await f.Db.Set<Ejecucion>().AsNoTracking().SingleAsync()).Estado);
    }

    [OrchestrationPostgresFact]
    public async Task CorrigeRespuestaInvalidaYPausaAntesDeAccionar()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        var solicitud = await f.Db.Set<Solicitud>().SingleAsync();
        Respuestas(f, async (r, n) =>
        {
            if (n == 1) return "respuesta sin protocolo";
            if (n == 2)
            {
                Assert.Contains("ERROR_RUNTIME", r.Texto);
                await using var other = f.NewDb();
                await f.NewRepo(other).Controlar(f.Office, f.User, solicitud.Id, "pausar", default);
                return Decision(pedido);
            }
            return "{\"accion\":\"entregar\",\"texto\":\"Leido\"}";
        });
        await f.Repo.Procesar(default);
        Assert.Equal("PAUSADA", (await f.Db.Set<Ejecucion>().AsNoTracking().SingleAsync()).Estado);
        Assert.Empty(await f.Db.Set<InvocacionHerramienta>().ToArrayAsync());
        await f.Repo.Controlar(f.Office, f.User, solicitud.Id, "reanudar", default);
        await f.Repo.Procesar(default);
        Assert.Equal(3, f.Calls);
        Assert.Single(await f.Db.Set<InvocacionHerramienta>().ToArrayAsync());
        Assert.Equal("COMPLETADA", (await f.Db.Set<Ejecucion>().AsNoTracking().SingleAsync()).Estado);
    }
    [OrchestrationPostgresFact]
    public async Task RecuperaHerramientaConfirmadaSinDuplicarla()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        var token = Guid.NewGuid();
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='EN_CURSO',"TokenArrendamiento"={token},"ArrendamientoHasta"={DateTimeOffset.UtcNow.AddMinutes(5)} WHERE "Id"={pedido.EjecucionId}""");
        var paso = await f.Repo.CargarPasoAsync(pedido.EjecucionId, token, ["NATIVO_ARTEFACTOS"], default);
        await f.Repo.GuardarRespuestaAsync(paso!, Decision(pedido), default);
        var motor = new MotorHerramientas(new InvocacionHerramientaRepository(f.Db, TimeProvider.System), [new LecturaArtefactosAdaptador(f.Db)]);
        var resultado = await motor.EjecutarAsync(f.Office, pedido with { ClaveIdempotencia = $"runtime:{pedido.EjecucionId}:1" }, default);
        Assert.Equal("COMPLETADA", resultado.Estado);
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "ArrendamientoHasta"={DateTimeOffset.UtcNow.AddSeconds(-1)} WHERE "Id"={pedido.EjecucionId}""");
        Respuestas(f, (r, n) =>
        {
            Assert.Contains("documento real", r.Texto);
            return Task.FromResult("{\"accion\":\"entregar\",\"texto\":\"Recuperado\"}");
        });
        Assert.True(await f.Repo.Procesar(default));
        Assert.Equal(1, f.Calls);
        Assert.Single(await f.Db.Set<InvocacionHerramienta>().ToArrayAsync());
        Assert.Single(await f.Db.Set<Mensaje>().Where(x => x.Tipo == "RESULTADO_HERRAMIENTA").ToArrayAsync());
    }

    [OrchestrationPostgresFact]
    public async Task CancelarDuranteModeloImpideHerramienta()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        var solicitud = await f.Db.Set<Solicitud>().SingleAsync();
        Respuestas(f, async (r, n) =>
        {
            await using var other = f.NewDb();
            await f.NewRepo(other).Controlar(f.Office, f.User, solicitud.Id, "cancelar", default);
            return Decision(pedido);
        });
        await f.Repo.Procesar(default);
        Assert.Empty(await f.Db.Set<InvocacionHerramienta>().ToArrayAsync());
        Assert.Equal("CANCELADA", (await f.Db.Set<Ejecucion>().AsNoTracking().SingleAsync()).Estado);
        Assert.False(await f.Repo.Procesar(default));
        Assert.Equal(1, f.Calls);
    }

    [OrchestrationPostgresFact]
    public async Task RespuestaAnteriorNoOcultaLlamadaInciertaDelSiguienteCiclo()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        var token = Guid.NewGuid();
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='EN_CURSO',"TokenArrendamiento"={token},"ArrendamientoHasta"={DateTimeOffset.UtcNow.AddMinutes(5)} WHERE "Id"={pedido.EjecucionId}""");
        var paso = await f.Repo.CargarPasoAsync(pedido.EjecucionId, token, ["NATIVO_ARTEFACTOS"], default);
        await f.Repo.GuardarRespuestaAsync(paso!, "formato corregible", default);
        await f.Repo.ObservarAsync(paso!, "ERROR_RUNTIME", "Corregir formato", null, default);
        var billing = await OrquestacionPostgresTests.Billing(f);
        var llamada = Nagaira.Office.Features.LlamadasModelo.Domain.Entities.LlamadaModelo.Crear(new(f.Office,
            pedido.EjecucionId, billing.Model.Id, billing.Model.ProveedorId, billing.Model.Credencial.Id,
            billing.Policy, "TEST", 1, "EN_CURSO", null, null, null, .001m, .001m, "USD", null, null), DateTimeOffset.UtcNow);
        f.Db.Add(llamada);
        await f.Db.SaveChangesAsync();
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "LlamadasModelo" SET "ClaveOperacion"={"modelo:" + pedido.EjecucionId + ":2"} WHERE "Id"={llamada.Id}""");
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "ArrendamientoHasta"={DateTimeOffset.UtcNow.AddSeconds(-1)} WHERE "Id"={pedido.EjecucionId}""");
        Assert.False(await f.Repo.Procesar(default));
        Assert.Equal("INCIERTA", (await f.Db.Set<Ejecucion>().AsNoTracking().SingleAsync()).Estado);
        Assert.Equal(0, f.Calls);
        Assert.Single(await f.Db.Set<Nagaira.Office.Features.LlamadasModelo.Domain.Entities.LlamadaModelo>().ToArrayAsync());
    }

}
