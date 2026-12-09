using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using Nagaira.Office.Tests.Router;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class ToolEngineTests
{
    [OrchestrationPostgresFact]
    public async Task CapacidadEnCursoEsTransitoriaPeroInciertaNoSeReintenta()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        await f.Db.Database.ExecuteSqlRawAsync("""UPDATE "PoliticasOrquestacion" SET "MaxHerramientasConcurrentes"=1""");
        var repo = new InvocacionHerramientaRepository(f.Db, TimeProvider.System);
        var adapters = new Dictionary<string, IAdaptadorHerramienta> { ["NATIVO_ARTEFACTOS"] = new LecturaArtefactosAdaptador(f.Db) };
        var primero = await repo.PrepararAsync(f.Office, pedido, adapters, default);
        var segundo = pedido with { ClaveIdempotencia = Guid.NewGuid().ToString() };
        await Assert.ThrowsAsync<HerramientaOcupadaException>(() => repo.PrepararAsync(f.Office, segundo, adapters, default));
        Assert.Single(await f.Db.Set<InvocacionHerramienta>().AsNoTracking().ToArrayAsync());
        await repo.FinalizarAsync(f.Office, primero.Invocacion.Id, primero.Token!.Value, null, "SIN_CONFIRMAR", default);
        await Assert.ThrowsAsync<DomainConflictException>(() => repo.PrepararAsync(f.Office, segundo, adapters, default));
        Assert.Single(await f.Db.Set<InvocacionHerramienta>().AsNoTracking().ToArrayAsync());
    }

    [OrchestrationPostgresFact]
    public async Task EliminarNoOcultaOperacionInciertaAunqueSeCanceleSuEjecucion()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        var adaptador = new Mock<IAdaptadorHerramienta>();
        adaptador.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adaptador.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), It.IsAny<string>())).Returns(new CotizacionHerramienta(0, "USD"));
        adaptador.Setup(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException());
        var motor = new MotorHerramientas(new InvocacionHerramientaRepository(f.Db, TimeProvider.System), [adaptador.Object]);
        Assert.Equal("INCIERTA", (await motor.EjecutarAsync(f.Office, pedido, default)).Estado);
        var id = (await f.Db.Set<Ejecucion>().AsNoTracking().SingleAsync()).ConversacionId!.Value;
        await f.Repo.Controlar(f.Office, f.User, id, "cancelar", default);
        var error = await Assert.ThrowsAsync<DomainValidationException>(() => f.Repo.Controlar(f.Office, f.User, id, "eliminar", default));
        Assert.Contains("operaciones o costos sin confirmar", error.Message);
        await using var db = f.NewDb();
        Assert.True((await db.Set<Nagaira.Office.Features.Conversaciones.Domain.Entities.Conversacion>().SingleAsync()).Activo);
        Assert.Equal("INCIERTA", (await db.Set<InvocacionHerramienta>().SingleAsync()).Estado);
        Assert.NotEmpty(await db.Set<InvocacionHerramientaRecurso>().ToArrayAsync());
    }
    [OrchestrationPostgresFact]
    public async Task FalloDeInicioSePersisteSinIncertidumbreNiRepetirIdempotencia()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(scope, "PERMITIDO");
        var adaptador = new Mock<IAdaptadorHerramienta>();
        adaptador.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adaptador.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), It.IsAny<string>())).Returns(new CotizacionHerramienta(0, "USD"));
        adaptador.Setup(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HerramientaNoIniciadaException());
        var motor = new MotorHerramientas(new InvocacionHerramientaRepository(scope.Db, TimeProvider.System), [adaptador.Object]);
        var resultado = await motor.EjecutarAsync(scope.Office, pedido, default);
        Assert.Equal("FALLIDA", resultado.Estado);
        Assert.Equal("PROCESO_NO_INICIADO", resultado.ErrorCodigo);
        Assert.Equal("LIQUIDADA", resultado.EstadoReserva);
        Assert.Equal(resultado.Id, (await motor.EjecutarAsync(scope.Office, pedido, default)).Id);
        adaptador.Verify(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [OrchestrationPostgresFact]
    public async Task RechazoHttpConservaCodigoSinRepetirOperacionIncierta()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(scope, "PERMITIDO");
        var adaptador = new Mock<IAdaptadorHerramienta>();
        adaptador.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adaptador.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), It.IsAny<string>())).Returns(new CotizacionHerramienta(0, "USD"));
        adaptador.Setup(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("detalle externo que no debe persistirse", null, System.Net.HttpStatusCode.Unauthorized));
        var motor = new MotorHerramientas(new InvocacionHerramientaRepository(scope.Db, TimeProvider.System), [adaptador.Object]);
        var resultado = await motor.EjecutarAsync(scope.Office, pedido, default);
        Assert.Equal("INCIERTA", resultado.Estado);
        Assert.Equal("HTTP_401", resultado.ErrorCodigo);
        Assert.Equal("INCIERTA", resultado.EstadoReserva);
        Assert.Equal(resultado.Id, (await motor.EjecutarAsync(scope.Office, pedido, default)).Id);
        adaptador.Verify(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("{\"type\":\"integer\"}", "1", true)]
    [InlineData("{\"type\":\"integer\"}", "1.5", false)]
    [InlineData("{\"type\":\"object\",\"additionalProperties\":false}", "{\"destino\":\"oculto\"}", false)]
    [InlineData("{\"type\":\"array\",\"minItems\":2}", "[1]", false)]
    [InlineData("{\"$ref\":\"https://example.invalid\"}", "{}", false)]
    public void ContratosFallanCerrados(string schema, string data, bool valido)
    {
        if (valido) EsquemaHerramienta.Validar(schema, data);
        else Assert.Throws<DomainValidationException>(() => EsquemaHerramienta.Validar(schema, data));
    }

    [Fact]
    public void HashIndependienteDelOrdenYRechazaDuplicados()
    {
        Assert.Equal(JsonOperacion.Hash("{\"a\":1,\"b\":2}"), JsonOperacion.Hash("{\"b\":2,\"a\":1}"));
        Assert.Throws<DomainValidationException>(() => JsonOperacion.Hash("{\"a\":1,\"a\":2}"));
    }

    [Fact]
    public void AccesoGeneralNoConcedeRecursosYProhibicionPrevalece()
    {
        var office = Guid.NewGuid(); var agent = Guid.NewGuid(); var permission = Guid.NewGuid();
        var tool = Guid.NewGuid(); var action = Guid.NewGuid(); var resource = Guid.NewGuid();
        var general = AgentePermiso.Crear(new(agent, permission, "PERMITIDO", office), DateTimeOffset.UtcNow);
        var scope = new AlcanceHerramienta(office, agent, permission, tool, action, resource, null, "LECTURA_ESCRITURA");
        Assert.Equal("PROHIBIDO", AutorizacionHerramientas.Evaluar([general], scope, DateTimeOffset.UtcNow).Nivel);
        var specific = AgentePermiso.Crear(new(agent, permission, "PERMITIDO", office), DateTimeOffset.UtcNow);
        specific.ConfigurarAlcance(office, tool, action, resource, null, "{\"modoAcceso\":\"LECTURA_ESCRITURA\"}", null, null, true, specific.Version);
        Assert.Equal("PERMITIDO", AutorizacionHerramientas.Evaluar([general, specific], scope, DateTimeOffset.UtcNow).Nivel);
        general.Actualizar(new(agent, permission, "PROHIBIDO", office), DateTimeOffset.UtcNow);
        Assert.Equal("PROHIBIDO", AutorizacionHerramientas.Evaluar([general, specific], scope, DateTimeOffset.UtcNow).Nivel);
    }

    [OrchestrationPostgresFact]
    public async Task LecturaRealAprobacionRecursoIdempotenciaYAuditoria()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(scope, "REQUIERE_APROBACION");
        var motor = Motor(scope.Db);
        var pending = await motor.EjecutarAsync(scope.Office, pedido, default);
        Assert.Equal("PENDIENTE_APROBACION", pending.Estado);
        Assert.Null(pending.FechaInicio);
        await motor.DecidirAsync(scope.Office, pending.Id, scope.User, true, default);
        var complete = await motor.EjecutarAsync(scope.Office, pedido, default);
        Assert.Equal("COMPLETADA", complete.Estado);
        Assert.Equal("LIQUIDADA", complete.EstadoReserva);
        var artifact = await scope.Db.Set<Artefacto>().SingleAsync(x => x.Id == complete.ResultadoArtefactoId);
        Assert.Contains("documento real", artifact.Ubicacion);
        Assert.Equal(complete.Id, (await motor.EjecutarAsync(scope.Office, pedido, default)).Id);
        Assert.Single(await scope.Db.Set<InvocacionHerramienta>().ToArrayAsync());
        Assert.NotNull((await scope.Db.Set<Aprobacion>().SingleAsync()).FechaConsumo);
        await Assert.ThrowsAsync<DomainValidationException>(() => motor.EjecutarAsync(scope.Office, pedido with { Parametros = "{\"otro\":true}" }, default));
    }

    [OrchestrationPostgresFact]
    public async Task ConcurrenciaNoDuplicaYRecuperacionReintentaLecturaSegura()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(scope, "PERMITIDO");
        await using var left = scope.NewDb(); await using var right = scope.NewDb();
        var resultados = await Task.WhenAll(Motor(left).EjecutarAsync(scope.Office, pedido, default), Motor(right).EjecutarAsync(scope.Office, pedido, default));
        Assert.Equal(resultados[0].Id, resultados[1].Id);
        Assert.Single(await scope.Db.Set<InvocacionHerramienta>().AsNoTracking().ToArrayAsync());
        var siguiente = pedido with { ClaveIdempotencia = Guid.NewGuid().ToString() };
        await using var db = scope.NewDb();
        var repository = new InvocacionHerramientaRepository(db, TimeProvider.System);
        var turno = await repository.PrepararAsync(scope.Office, siguiente,
            new Dictionary<string, IAdaptadorHerramienta> { ["NATIVO_ARTEFACTOS"] = new LecturaArtefactosAdaptador(db) }, default);
        await db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "InvocacionesHerramientas" SET "ArrendamientoHasta"={DateTimeOffset.UtcNow.AddSeconds(-1)} WHERE "Id"={turno.Invocacion.Id}""");
        db.ChangeTracker.Clear();
        await repository.RecuperarAsync(scope.Office, default);
        Assert.Equal("COMPLETADA", (await Motor(db).EjecutarAsync(scope.Office, siguiente, default)).Estado);
        Assert.Single(await db.Set<Nagaira.Office.Features.EventosEjecucion.Domain.Entities.EventoEjecucion>()
            .Where(e => e.InvocacionHerramientaId == turno.Invocacion.Id && e.Tipo == "HERRAMIENTA_REINTENTO").ToArrayAsync());
        Assert.Equal(2, await db.Set<InvocacionHerramienta>().CountAsync());
        Assert.Equal("COMPLETADA", (await Motor(db).ReintentarAsync(scope.Office, turno.Invocacion.Id, default)).Estado);
        Assert.Equal(2, await db.Set<InvocacionHerramienta>().CountAsync());
    }

    [OrchestrationPostgresFact]
    public async Task RevocacionYParametrosNuevosNoReutilizanAprobacion()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(scope, "REQUIERE_APROBACION");
        var motor = Motor(scope.Db);
        var pendiente = await motor.EjecutarAsync(scope.Office, pedido, default);
        await motor.DecidirAsync(scope.Office, pendiente.Id, scope.User, true, default);
        var permiso = await scope.Db.Set<AgentePermiso>().SingleAsync(x => x.RecursoId == pedido.Recursos[0].RecursoId);
        permiso.Actualizar(new(permiso.AgenteId, permiso.PermisoId, "PROHIBIDO", scope.Office), DateTimeOffset.UtcNow);
        await scope.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DomainValidationException>(() => motor.EjecutarAsync(scope.Office, pedido, default));
        scope.Db.ChangeTracker.Clear();
        Assert.Null((await scope.Db.Set<InvocacionHerramienta>().SingleAsync()).FechaInicio);
        var original = await scope.Db.Set<RecursoTrabajo>().SingleAsync(x => x.Id == pedido.Recursos[0].RecursoId);
        var segundo = RecursoTrabajo.Crear(scope.Office, Guid.NewGuid(), original.DatosActuales() with { Codigo = "sin-permiso" }, DateTimeOffset.UtcNow);
        scope.Db.Add(segundo);
        await scope.Db.SaveChangesAsync();
        permiso = await scope.Db.Set<AgentePermiso>().SingleAsync(x => x.RecursoId == original.Id);
        permiso.Actualizar(new(permiso.AgenteId, permiso.PermisoId, "PERMITIDO", scope.Office), DateTimeOffset.UtcNow);
        await scope.Db.SaveChangesAsync();
        var multiple = await motor.EjecutarAsync(scope.Office, pedido with { ClaveIdempotencia = Guid.NewGuid().ToString(),
            Recursos = [pedido.Recursos[0], new(segundo.Id, "origen", "LECTURA")] }, default);
        Assert.Equal("DENEGADA", multiple.Estado);
        Assert.Null(multiple.FechaInicio);
        Assert.Null((await scope.Db.Set<Aprobacion>().SingleAsync()).FechaConsumo);
    }

    [OrchestrationPostgresFact]
    public async Task ModelosYHerramientasCompartenPresupuesto()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(scope, "PERMITIDO");
        var adapter = new Mock<IAdaptadorHerramienta>();
        adapter.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adapter.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), "USD")).Returns(new CotizacionHerramienta(9, "USD"));
        adapter.Setup(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResultadoHerramienta("{}", 9));
        var motor = new MotorHerramientas(new InvocacionHerramientaRepository(scope.Db, TimeProvider.System), [adapter.Object]);
        Assert.Equal("COMPLETADA", (await motor.EjecutarAsync(scope.Office, pedido, default)).Estado);
        await Assert.ThrowsAsync<DomainValidationException>(() => motor.EjecutarAsync(scope.Office,
            pedido with { ClaveIdempotencia = Guid.NewGuid().ToString() }, default));
        scope.Db.ChangeTracker.Clear();
        var billing = await OrquestacionPostgresTests.Billing(scope);
        var token = Guid.NewGuid();
        await scope.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "TokenArrendamiento"={token},"ArrendamientoHasta"={DateTimeOffset.UtcNow.AddMinutes(5)} WHERE "Id"={pedido.EjecucionId}""");
        var call = Nagaira.Office.Features.LlamadasModelo.Domain.Entities.LlamadaModelo.Crear(new(scope.Office, pedido.EjecucionId,
            billing.Model.Id, billing.Model.ProveedorId, billing.Model.Credencial.Id, billing.Policy, "TEST", 1,
            "EN_CURSO", null, null, null, .001m, .001m, "USD", null, null), DateTimeOffset.UtcNow);
        await Assert.ThrowsAsync<DomainValidationException>(() => new Nagaira.Office.Features.Orquestacion.Infrastructure.PresupuestoOrquestacion(scope.Db)
            .Iniciar(call, new(scope.Office, pedido.EjecucionId, "x", 1024, ["TEXTO"], [billing.Model.Credencial.Id],
                TokenProcesamiento: token), billing.Model, default));
        Assert.Equal(1, await scope.Db.Set<InvocacionHerramienta>().CountAsync());
    }

    private static MotorHerramientas Motor(Nagaira.Office.Infrastructure.Persistence.OfficeDbContext db)
        => new(new InvocacionHerramientaRepository(db, TimeProvider.System), [new LecturaArtefactosAdaptador(db)]);

    internal static async Task<SolicitarHerramienta> Preparar(OrquestacionPostgresTests.Scope f, string nivel, bool requiereEntorno = false)
    {
        var policy = OrquestacionPostgresTests.Scope.Policy();
        policy.MaxReintentosSeguros = 1; policy.MaxInvocacionesPorSolicitud = 20; policy.MaxHerramientasConcurrentes = 4;
        await f.Repo.Configurar(f.Office, new(f.Coordinator, policy), default);
        await f.Repo.Crear(f.Office, f.User, new(Guid.NewGuid(), "Leer documento"), default);
        var execution = await f.Db.Set<Ejecucion>().SingleAsync();
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='EN_CURSO' WHERE "Id"={execution.Id}""");
        var now = DateTimeOffset.UtcNow;
        var conexion = ConexionHerramienta.Crear(f.Office, Guid.NewGuid(), new("native", "Nativo", null, "NATIVO_ARTEFACTOS", "{}", null), now);
        var tool = Herramienta.Crear(new(f.Office, "Lectura", null, "LECTURA", "NATIVO", "{}"), now);
        tool.ConfigurarConexion(conexion.Id, tool.Version);
        var permission = await f.Db.Set<Permiso>().SingleAsync(x => x.Codigo == "ORQUESTAR");
        var action = AccionHerramienta.Crear(f.Office, Guid.NewGuid(), new(tool.Id, "leer", 1, "Leer", "Leer artefactos",
            "{\"type\":\"object\",\"additionalProperties\":false}", "{\"type\":\"object\"}", "{}",
            "{\"origen\":{\"tipos\":[\"documentos\"],\"modoAcceso\":\"LECTURA\"}}", true, requiereEntorno, permission.Id, "LECTURA", "CONTROL_LOCAL", 30, 65536), now);
        var artifact = Artefacto.Crear(new(f.Office, execution.SolicitudId, null, execution.Id, "Documento", "JSON", "json:{\"texto\":\"documento real\"}"), now);
        var resource = RecursoTrabajo.Crear(f.Office, Guid.NewGuid(), new("doc", "Documento", null, "documentos", "artefacto:" + artifact.Id,
            "{}", null, null, null, null), now);
        f.Db.AddRange(conexion, tool, action, artifact, resource);
        f.Db.Add(AgenteHerramienta.Crear(new(f.Office, f.Coordinator, tool.Id), now));
        var grant = AgentePermiso.Crear(new(f.Coordinator, permission.Id, nivel, f.Office), now);
        grant.ConfigurarAlcance(f.Office, tool.Id, action.Id, resource.Id, null, "{}", null, null, true, grant.Version);
        f.Db.Add(grant);
        await f.Db.SaveChangesAsync();
        f.Db.ChangeTracker.Clear();
        return new(execution.Id, action.Id, null, Guid.NewGuid().ToString(), "{}", [new(resource.Id, "origen", "LECTURA")]);
    }
}
