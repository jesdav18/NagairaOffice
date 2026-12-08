using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Nagaira.Office.Tests.Router;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.AgentRuntime.Application;
using Nagaira.Office.Features.Orquestacion.Infrastructure;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.CatalogoGrafico.Application;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class ExternalIntegrationPostgresTests
{
    [OrchestrationPostgresFact]
    public async Task RestAprobacionConcurrenciaAuditoriaYRecuperacionSinDuplicar()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "REQUIERE_APROBACION");
        var calls = 0;
        var transporte = Transporte(() => Interlocked.Increment(ref calls));
        var motor = Motor(f.Db, transporte);
        var pendiente = await motor.EjecutarAsync(f.Office, pedido, default);
        Assert.Equal("PENDIENTE_APROBACION", pendiente.Estado);
        Assert.Equal(0, calls);
        await motor.DecidirAsync(f.Office, pendiente.Id, f.User, true, default);
        await using var left = f.NewDb();
        await using var right = f.NewDb();
        var resultados = await Task.WhenAll(Motor(left, transporte).EjecutarAsync(f.Office, pedido, default),
            Motor(right, transporte).EjecutarAsync(f.Office, pedido, default));
        Assert.Equal(resultados[0].Id, resultados[1].Id);
        Assert.Equal(1, calls);
        f.Db.ChangeTracker.Clear();
        var terminada = await motor.EjecutarAsync(f.Office, pedido, default);
        Assert.Equal("COMPLETADA", terminada.Estado);
        Assert.Equal(0.2m, terminada.CostoContabilizado);
        var artifact = await f.Db.Set<Artefacto>().SingleAsync(x => x.Id == terminada.ResultadoArtefactoId);
        Assert.Contains("cuenta verificada", artifact.Ubicacion);
        Assert.Equal(1, calls);
        var incierta = new Mock<ITransporteExterno>();
        incierta.Setup(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>())).ThrowsAsync(new IOException("conexion interrumpida"));
        var siguiente = pedido with { ClaveIdempotencia = Guid.NewGuid().ToString() };
        var otro = Motor(f.Db, incierta.Object);
        var nueva = await otro.EjecutarAsync(f.Office, siguiente, default);
        await otro.DecidirAsync(f.Office, nueva.Id, f.User, true, default);
        Assert.Equal("INCIERTA", (await otro.EjecutarAsync(f.Office, siguiente, default)).Estado);
        await Assert.ThrowsAsync<DomainValidationException>(() => otro.ReintentarAsync(f.Office, nueva.Id, default));
        await otro.EjecutarAsync(f.Office, siguiente, default);
        incierta.Verify(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [OrchestrationPostgresFact]
    public async Task CredencialesAisladasDestinosRevocacionYVersionAprobada()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "REQUIERE_APROBACION");
        var credencial = ProveedorCredencial.Crear(new(null, f.Office, "API externa", "env:EXTERNAL_TEST"), DateTimeOffset.UtcNow);
        credencial.Configurar("TOKEN", "{\"origenes\":[\"https://api.example.test\"]}", null, null, credencial.Version);
        f.Db.Add(credencial);
        var conexion = await f.Db.Set<ConexionHerramienta>().SingleAsync();
        var config = ExternalIntegrationsTests.Config with { Autenticacion = "BEARER" };
        conexion.Actualizar(conexion.DatosActuales() with { CredencialId = credencial.Id,
            Configuracion = JsonSerializer.Serialize(config, ConfiguracionExterna.Json) }, conexion.Revision, true, DateTimeOffset.UtcNow);
        await f.Db.SaveChangesAsync();
        var almacen = new Mock<IAlmacenSecretos>();
        almacen.Setup(x => x.ResolverAsync(It.IsAny<CredencialRouter>(), f.Office, It.IsAny<CancellationToken>())).ReturnsAsync(new Secreto("solo-en-memoria"));
        var resolver = new CredencialExterna(f.Db, almacen.Object, TimeProvider.System);
        var request = new PeticionExterna(f.Office, credencial.Id, config, new Uri(config.UrlBase), "GET", null,
            new Dictionary<string, string>(), 1024, VersionCredencial: credencial.Version);
        Assert.Equal("solo-en-memoria", await resolver.ResolverAsync(request, default));
        await Assert.ThrowsAsync<DomainValidationException>(() => resolver.ResolverAsync(request with { OficinaId = Guid.NewGuid() }, default));
        await Assert.ThrowsAsync<DomainValidationException>(() => resolver.ResolverAsync(request with { Destino = new Uri("https://otro.example") }, default));
        var motor = Motor(f.Db, Transporte(() => throw new Exception("No debe ejecutar")));
        var pendiente = await motor.EjecutarAsync(f.Office, pedido, default);
        await motor.DecidirAsync(f.Office, pendiente.Id, f.User, true, default);
        credencial = await f.Db.Set<ProveedorCredencial>().SingleAsync(x => x.Id == credencial.Id);
        credencial.Configurar("TOKEN", credencial.DestinoAutorizado, null, null, credencial.Version);
        await f.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DomainValidationException>(() => motor.EjecutarAsync(f.Office, pedido, default));
        await Assert.ThrowsAsync<DomainValidationException>(() => resolver.ResolverAsync(request, default));
        f.Db.ChangeTracker.Clear();
        credencial = await f.Db.Set<ProveedorCredencial>().SingleAsync(x => x.Id == credencial.Id);
        credencial.DarDeBaja(DateTimeOffset.UtcNow);
        await f.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DomainValidationException>(() => resolver.ResolverAsync(request with { VersionCredencial = null }, default));
        Assert.DoesNotContain("EXTERNAL_TEST", string.Join("", await f.Db.Set<Artefacto>().Select(x => x.Ubicacion).ToArrayAsync()));
    }

    [OrchestrationPostgresFact]
    public async Task RuntimeUsaRestYEntregaSinAceptarAutomaticamente()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await Preparar(f, "PERMITIDO");
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='PENDIENTE' WHERE "Id"={pedido.EjecucionId}""");
        var llamadas = 0;
        f.Router.Setup(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((SolicitudRouter r, CancellationToken _) =>
            {
                var texto = Interlocked.Increment(ref llamadas) == 1 ? JsonSerializer.Serialize(new
                {
                    accion = "herramienta", accionId = pedido.AccionId, parametros = new { limite = 3 }, recursos = pedido.Recursos
                }, new JsonSerializerOptions(JsonSerializerDefaults.Web)) : "{\"accion\":\"entregar\",\"texto\":\"Cuenta consultada\"}";
                if (llamadas == 2) Assert.Contains("cuenta verificada", r.Texto);
                return new Nagaira.Office.Features.Router.Application.ResultadoRouter(true, null, null, texto, null, 1);
            });
        var count = 0;
        var motor = Motor(f.Db, Transporte(() => Interlocked.Increment(ref count)));
        var repo = new OrquestacionRepository(f.Db, new IntegridadGrafoTareas(new Nagaira.Office.Features.Shared.Infrastructure.IntegridadRepository(f.Db)), Options.Create(new CatalogoOptions()),
            TimeProvider.System, new RuntimeAgentes(f.Router.Object, motor));
        Assert.True(await repo.Procesar(default));
        Assert.Equal(2, llamadas);
        Assert.Equal(1, count);
        f.Db.ChangeTracker.Clear();
        Assert.Equal("COMPLETADA", (await f.Db.Set<Ejecucion>().SingleAsync()).Estado);
        Assert.Equal("EN_REVISION", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
        var approval = await f.Db.Set<Aprobacion>().SingleAsync(x => x.Accion == "ACEPTAR_SOLICITUD");
        await repo.Aprobar(f.Office, f.User, approval.Id, new(true, "Validado"), default);
        Assert.Equal("ACEPTADA", (await f.Db.Set<Solicitud>().AsNoTracking().SingleAsync()).Estado);
    }

    private static ITransporteExterno Transporte(Action callback)
    {
        var mock = new Mock<ITransporteExterno>();
        mock.Setup(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PeticionExterna p, CancellationToken _) =>
            {
                callback();
                Assert.Contains("cuenta-1", p.Destino.AbsoluteUri);
                return new(200, "{\"texto\":\"cuenta verificada\"}", null);
            });
        return mock.Object;
    }

    private static MotorHerramientas Motor(Nagaira.Office.Infrastructure.Persistence.OfficeDbContext db, ITransporteExterno transport)
        => new(new InvocacionHerramientaRepository(db, TimeProvider.System), [new RestAdaptador(transport)]);

    private static async Task<SolicitarHerramienta> Preparar(OrquestacionPostgresTests.Scope f, string nivel)
    {
        var pedido = await ToolEngineTests.Preparar(f, nivel);
        var conexion = await f.Db.Set<ConexionHerramienta>().SingleAsync();
        conexion.Actualizar(conexion.DatosActuales() with { TipoAdaptador = "REST",
            Configuracion = JsonSerializer.Serialize(ExternalIntegrationsTests.Config, ConfiguracionExterna.Json) }, conexion.Revision, true, DateTimeOffset.UtcNow);
        var resource = await f.Db.Set<RecursoTrabajo>().SingleAsync();
        resource.Actualizar(resource.DatosActuales() with { Localizador = "account:cuenta-1", Configuracion = "{\"id\":\"cuenta-1\"}" }, resource.Revision, true, DateTimeOffset.UtcNow);
        var original = await f.Db.Set<AccionHerramienta>().SingleAsync();
        var action = AccionHerramienta.Crear(f.Office, Guid.NewGuid(), original.DatosActuales() with
        {
            Version = 2, ModoIdempotencia = "SIN_GARANTIA", EsquemaEntrada = "{\"type\":\"object\",\"properties\":{\"limite\":{\"type\":\"integer\"}},\"required\":[\"limite\"],\"additionalProperties\":false}",
            ConfiguracionOperacion = JsonSerializer.Serialize(ExternalIntegrationsTests.Operacion(), ConfiguracionExterna.Json)
        }, DateTimeOffset.UtcNow);
        f.Db.Add(action);
        var grant = await f.Db.Set<AgentePermiso>().SingleAsync(x => x.RecursoId == resource.Id);
        grant.ConfigurarAlcance(f.Office, action.HerramientaId, action.Id, resource.Id, null, "{}", null, null, true, grant.Version);
        await f.Db.SaveChangesAsync();
        f.Db.ChangeTracker.Clear();
        return pedido with { AccionId = action.Id, Parametros = "{\"limite\":3}" };
    }
}
