using System.Text.Json;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.EjecucionAislada.Application;
using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.EjecucionAislada.Infrastructure;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Infrastructure;
using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Features.AgentRuntime.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Tests.Router;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class DockerPostgresFactAttribute : FactAttribute
{
    public DockerPostgresFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NAGAIRA_DOCKER_IMAGE"))
            || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NAGAIRA_ORCHESTRATION_TEST")))
            Skip = "Requiere Docker y PostgreSQL aislado.";
    }
}

public sealed class DockerPostgresTests
{
    [DockerPostgresFact]
    public async Task SolicitudEjecutaHerramientaRealYSeAceptaSinDuplicarEfectos()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var settings = DockerWorkerTests.Crear().Options;
        var pedido = await Preparar(f, settings, "PERMITIDO");
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='PENDIENTE' WHERE "Id"={pedido.EjecucionId}""");
        var llamadas = 0;
        f.Router.Setup(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((SolicitudRouter r, CancellationToken _) =>
            {
                var n = Interlocked.Increment(ref llamadas);
                if (n == 2) Assert.Contains("correcto", r.Texto);
                var texto = n == 1 ? JsonSerializer.Serialize(new
                {
                    accion = "herramienta", accionId = pedido.AccionId, entornoId = pedido.EntornoId,
                    parametros = JsonSerializer.Deserialize<JsonElement>(pedido.Parametros), recursos = pedido.Recursos
                }, JsonDocker.Opciones) : "{\"accion\":\"entregar\",\"texto\":\"Documento creado y persistido\"}";
                return new Nagaira.Office.Features.Router.Application.ResultadoRouter(true, null, null, texto, null, 1);
            });
        var motor = Motor(f.Db, settings);
        var repo = new OrquestacionRepository(f.Db,
            new IntegridadGrafoTareas(new Nagaira.Office.Features.Shared.Infrastructure.IntegridadRepository(f.Db)),
            Options.Create(new CatalogoOptions()), TimeProvider.System, new RuntimeAgentes(f.Router.Object, motor));
        Assert.True(await repo.Procesar(default));
        f.Db.ChangeTracker.Clear();
        var invocacion = await f.Db.Set<InvocacionHerramienta>().SingleAsync();
        Assert.Equal("COMPLETADA", invocacion.Estado);
        Assert.Equal("EN_REVISION", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
        var repetida = await motor.EjecutarAsync(f.Office, pedido with { ClaveIdempotencia = invocacion.ClaveIdempotencia }, default);
        Assert.Equal(invocacion.Id, repetida.Id);
        Assert.Single(Directory.GetFiles(settings.Value.DirectorioSnapshots, "*.tar"));
        var aprobacion = await f.Db.Set<Aprobacion>().SingleAsync(x => x.Accion == "ACEPTAR_SOLICITUD");
        await repo.Aprobar(f.Office, f.User, aprobacion.Id, new(true, "Verificado"), default);
        Assert.Equal("ACEPTADA", (await f.Db.Set<Solicitud>().AsNoTracking().SingleAsync()).Estado);
        Assert.Equal(2, llamadas);
    }

    [DockerPostgresFact]
    public async Task AprobacionYConcurrenciaEjecutanUnaSolaInvocacion()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var settings = DockerWorkerTests.Crear().Options;
        var pedido = await Preparar(f, settings, "REQUIERE_APROBACION");
        var motor = Motor(f.Db, settings);
        var pendiente = await motor.EjecutarAsync(f.Office, pedido, default);
        Assert.Equal("PENDIENTE_APROBACION", pendiente.Estado);
        Assert.False(Directory.Exists(settings.Value.DirectorioSnapshots));
        await motor.DecidirAsync(f.Office, pendiente.Id, f.User, true, default);
        await using var otro = f.NewDb();
        await Task.WhenAll(motor.EjecutarAsync(f.Office, pedido, default), Motor(otro, settings).EjecutarAsync(f.Office, pedido, default));
        f.Db.ChangeTracker.Clear();
        Assert.Equal("COMPLETADA", (await f.Db.Set<InvocacionHerramienta>().SingleAsync()).Estado);
        Assert.Single(Directory.GetFiles(settings.Value.DirectorioSnapshots, "*.tar"));
    }

    [DockerPostgresFact]
    public async Task RevocacionAntesDeEjecutarImpideCrearEspacio()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var settings = DockerWorkerTests.Crear().Options;
        var pedido = await Preparar(f, settings, "REQUIERE_APROBACION");
        var motor = Motor(f.Db, settings);
        var pendiente = await motor.EjecutarAsync(f.Office, pedido, default);
        await motor.DecidirAsync(f.Office, pendiente.Id, f.User, true, default);
        var regla = await f.Db.Set<AgentePermiso>().SingleAsync(x => x.RecursoId == pedido.Recursos[0].RecursoId);
        regla.Actualizar(new(regla.AgenteId, regla.PermisoId, "PROHIBIDO", f.Office), DateTimeOffset.UtcNow);
        await f.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DomainValidationException>(() => motor.EjecutarAsync(f.Office, pedido, default));
        Assert.False(Directory.Exists(settings.Value.DirectorioSnapshots));
    }

    [OrchestrationPostgresFact]
    public async Task ParametrosConNombreEnLugarDeUuidFallanAntesDeInvocarDocker()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var settings = Options.Create(new DockerWorkerOptions
        {
            Ejecutable = Path.GetFullPath("docker-test.exe"), Contexto = "test",
            DirectorioSnapshots = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()),
            ImagenesAutorizadas = ["sha256:test"], MaxSnapshotBytes = 33554432,
            MaxArchivos = 100, MaxAlmacenamientoBytes = 67108864, TiempoLimpiezaSegundos = 30
        });
        var pedido = await Preparar(f, settings, "PERMITIDO");
        var process = new Mock<IProcesoDocker>(MockBehavior.Strict);
        var storage = new Mock<IAlmacenEspacios>(MockBehavior.Strict);
        var motor = new MotorHerramientas(new InvocacionHerramientaRepository(f.Db, TimeProvider.System),
            [new DockerAdaptador(new(settings), process.Object, storage.Object)]);
        var invalid = pedido with { Parametros = JsonSerializer.Serialize(new { recursoId = pedido.Recursos[0].RecursoId, repositorioId = "jesdav18/Naga" }) };
        var error = await Assert.ThrowsAsync<DomainValidationException>(() => motor.EjecutarAsync(f.Office, invalid, default));
        Assert.Contains("repositorioId", error.Message);
        Assert.Empty(await f.Db.Set<InvocacionHerramienta>().ToArrayAsync());
        process.VerifyNoOtherCalls(); storage.VerifyNoOtherCalls();
    }

    [OrchestrationPostgresFact]
    public async Task EjecutableInexistenteFallaSinEfectosNiIncertidumbre()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var settings = Options.Create(new DockerWorkerOptions
        {
            Ejecutable = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".exe"), Contexto = "test",
            DirectorioSnapshots = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()),
            ImagenesAutorizadas = ["sha256:test"], MaxSnapshotBytes = 33554432,
            MaxArchivos = 100, MaxAlmacenamientoBytes = 67108864, TiempoLimpiezaSegundos = 30
        });
        var pedido = await Preparar(f, settings, "PERMITIDO");
        var storage = new Mock<IAlmacenEspacios>(MockBehavior.Strict);
        var turno = new Mock<IAsyncDisposable>();
        turno.Setup(x => x.DisposeAsync()).Returns(ValueTask.CompletedTask);
        storage.Setup(x => x.BloquearAsync(It.IsAny<PlanDocker>(), It.IsAny<CancellationToken>())).ReturnsAsync(turno.Object);
        storage.Setup(x => x.LeerAsync(It.IsAny<PlanDocker>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Dictionary<Guid, string>());
        var motor = new MotorHerramientas(new InvocacionHerramientaRepository(f.Db, TimeProvider.System),
            [new DockerAdaptador(new(settings), new ProcesoDocker(settings), storage.Object)]);
        var resultado = await motor.EjecutarAsync(f.Office, pedido, default);
        Assert.Equal("FALLIDA", resultado.Estado);
        Assert.Equal("PROCESO_NO_INICIADO", resultado.ErrorCodigo);
        Assert.Equal(0, resultado.CostoContabilizado);
        storage.Verify(x => x.GuardarAsync(It.IsAny<PlanDocker>(), It.IsAny<IReadOnlyDictionary<Guid, string>>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    internal static MotorHerramientas Motor(OfficeDbContext db, IOptions<DockerWorkerOptions> settings)
        => new(new InvocacionHerramientaRepository(db, TimeProvider.System),
            [new DockerAdaptador(new(settings), new ProcesoDocker(settings), new AlmacenEspacios(settings, TimeProvider.System))]);

    internal static async Task<SolicitarHerramienta> Preparar(OrquestacionPostgresTests.Scope f,
        IOptions<DockerWorkerOptions> settings, string nivel)
    {
        var pedido = await ToolEngineTests.Preparar(f, nivel, true);
        var now = DateTimeOffset.UtcNow;
        var conexion = await f.Db.Set<ConexionHerramienta>().SingleAsync();
        conexion.Actualizar(conexion.DatosActuales() with { TipoAdaptador = "DOCKER" }, conexion.Revision, true, now);
        var entorno = EntornoEjecucion.Crear(f.Office, Guid.NewGuid(), new("aislado", "Aislado", "DOCKER",
            JsonSerializer.Serialize(new ConfiguracionDocker(settings.Value.ImagenesAutorizadas[0]), JsonDocker.Opciones), null,
            1000, 268435456, 33554432, 32, 30, "{\"modo\":\"SIN_RED\"}", "{\"raiz\":\"/workspace\"}",
            "{\"acciones\":[\"escribir\"],\"comandos\":[]}", "{}", "REANUDABLE", 0), now);
        f.Db.Add(entorno);
        var recurso = await f.Db.Set<RecursoTrabajo>().SingleAsync();
        recurso.Actualizar(recurso.DatosActuales() with { Localizador = "espacio:prueba", EntornoEjecucionId = entorno.Id,
            ModoComparticion = "COMPARTIDO" }, recurso.Revision, true, now);
        var original = await f.Db.Set<AccionHerramienta>().SingleAsync();
        var accion = AccionHerramienta.Crear(f.Office, Guid.NewGuid(), original.DatosActuales() with
        {
            Version = 2, ClaseEfecto = "ESCRITURA", EsquemaEntrada = "{\"type\":\"object\"}",
            ConfiguracionOperacion = "{\"operacion\":\"escribir\",\"costoMaximo\":0,\"moneda\":\"USD\"}",
            RolesRecursos = "{\"origen\":{\"tipos\":[\"documentos\"],\"modoAcceso\":\"LECTURA_ESCRITURA\"}}"
        }, now);
        f.Db.Add(accion);
        var permiso = await f.Db.Set<AgentePermiso>().SingleAsync(x => x.RecursoId == recurso.Id);
        permiso.ConfigurarAlcance(f.Office, accion.HerramientaId, accion.Id, recurso.Id, entorno.Id, "{}", null, null, true, permiso.Version);
        await f.Db.SaveChangesAsync();
        f.Db.ChangeTracker.Clear();
        return pedido with { AccionId = accion.Id, EntornoId = entorno.Id,
            Parametros = JsonSerializer.Serialize(new { recursoId = recurso.Id, ruta = "informe.txt", contenido = "documento real" }),
            Recursos = [new(recurso.Id, "origen", "LECTURA_ESCRITURA")] };
    }
}
