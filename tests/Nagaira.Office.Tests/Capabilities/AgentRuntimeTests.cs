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
                return Task.FromResult(Decision(pedido));
            }
            Assert.Contains("documento real", r.Texto);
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
