using System.Data.Common;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Options;
using Moq;
using Npgsql;
using Nagaira.Office.Features.AgentRuntime.Application;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Infrastructure;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Router.Infrastructure.Persistence;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Tests.Capabilities;
using Nagaira.Office.Tests.Router;

namespace Nagaira.Office.Tests.Persistence;

public sealed class RecuperacionPersistenciaTests
{
    private sealed class Diario : IDisposable
    {
        private readonly string raiz = Path.Combine(Path.GetTempPath(), "nagaira-recovery-" + Guid.NewGuid().ToString("N"));
        public RegistroRecuperacion Abrir() => new(Path.Combine(raiz, "recibos"),
            DataProtectionProvider.Create(new DirectoryInfo(Path.Combine(raiz, "claves"))));
        public void Dispose() { if (Directory.Exists(raiz)) Directory.Delete(raiz, true); }
    }

    private sealed class CortarConexion(string connection) : DbCommandInterceptor
    {
        public Func<DbCommand, bool>? Cuando;
        public int Cortes;
        public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken ct = default)
        {
            await Cortar(command, ct);
            return result;
        }
        public override async ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(DbCommand command,
            CommandEventData eventData, InterceptionResult<int> result, CancellationToken ct = default)
        {
            await Cortar(command, ct);
            return result;
        }
        private async Task Cortar(DbCommand command, CancellationToken ct)
        {
            if (Cuando?.Invoke(command) == true)
            {
                Cuando = null;
                Cortes++;
                var pid = ((NpgsqlConnection)command.Connection!).ProcessID;
                await using var control = new NpgsqlConnection(connection);
                await control.OpenAsync(ct);
                await using var terminar = new NpgsqlCommand("SELECT pg_terminate_backend(@pid)", control);
                terminar.Parameters.AddWithValue("pid", pid);
                await terminar.ExecuteScalarAsync(ct);
            }
        }
    }

    private sealed class PerderConfirmacionCommit : DbTransactionInterceptor
    {
        public bool Activo;
        public int Fallos;
        public override Task TransactionCommittedAsync(DbTransaction transaction, TransactionEndEventData eventData,
            CancellationToken ct = default)
        {
            if (Activo)
            {
                Activo = false;
                Fallos++;
                throw new NpgsqlException("Confirmacion de commit perdida", new TimeoutException());
            }
            return Task.CompletedTask;
        }
    }

    private static OfficeDbContext Db(OrquestacionPostgresTests.Scope f, params IInterceptor[] interceptores)
        => new(new DbContextOptionsBuilder<OfficeDbContext>().UseNpgsql(f.Connection).AddInterceptors(interceptores).Options);

    private static OrquestacionRepository Orquestacion(OfficeDbContext db, IRouterAppService router,
        RegistroRecuperacion diario, params IAdaptadorHerramienta[] adaptadores)
        => new(db, new(new IntegridadRepository(db)), Options.Create(new CatalogoOptions()), TimeProvider.System,
            new RuntimeAgentes(router, new(new InvocacionHerramientaRepository(db, TimeProvider.System, diario), adaptadores)), diario);

    private static RouterRepository Router(OfficeDbContext db, RegistroRecuperacion diario)
        => new(db, new(db, TimeProvider.System), TimeProvider.System, new(db), diario);

    private static RecuperacionPersistencia Recuperacion(OfficeDbContext db, OrquestacionRepository orquestacion, RegistroRecuperacion diario)
        => new(diario, new InvocacionHerramientaRepository(db, TimeProvider.System, diario), Router(db, diario), orquestacion, db);

    [OrchestrationPostgresFact]
    public async Task ConexionPerdidaTrasOperacionRecuperaResultadoSinRepetirHerramienta()
        => await RecuperarHerramienta(false);

    [OrchestrationPostgresFact]
    public async Task CommitConfirmadoConRespuestaPerdidaNoDuplicaResultadoNiAuditoria()
        => await RecuperarHerramienta(true);

    private static async Task RecuperarHerramienta(bool despuesCommit)
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO");
        var corte = new CortarConexion(f.Connection);
        var commit = new PerderConfirmacionCommit();
        await using var db = Db(f, corte, commit);
        var adaptador = new Mock<IAdaptadorHerramienta>();
        adaptador.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adaptador.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), "USD")).Returns(new CotizacionHerramienta(0, "USD"));
        adaptador.Setup(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                if (despuesCommit) commit.Activo = true;
                else corte.Cuando = c => c.CommandText.Contains("FROM \"InvocacionesHerramientas\"");
                return new ResultadoHerramienta("""{"evidencia":"resultado original"}""", 0);
            });
        var diario = archivos.Abrir();
        var motor = new MotorHerramientas(new InvocacionHerramientaRepository(db, TimeProvider.System, diario), [adaptador.Object]);
        var fallo = await Assert.ThrowsAnyAsync<Exception>(() => motor.EjecutarAsync(f.Office, pedido, default));
        Assert.True(FallosPersistencia.EsTransitorio(fallo));
        Assert.Single(await diario.LeerAsync<ConfirmacionHerramienta>("herramienta", default));

        // Simulate a new process/context and re-open encrypted evidence using persisted keys.
        await using var nuevo = f.NewDb();
        var reabierto = archivos.Abrir();
        var orq = Orquestacion(nuevo, f.Router.Object, reabierto, adaptador.Object);
        await using var paralelo = f.NewDb();
        var orqParalelo = Orquestacion(paralelo, f.Router.Object, archivos.Abrir(), adaptador.Object);
        await Task.WhenAll(Recuperacion(nuevo, orq, reabierto).ProcesarAsync(default),
            Recuperacion(paralelo, orqParalelo, archivos.Abrir()).ProcesarAsync(default));
        await Recuperacion(nuevo, orq, reabierto).ProcesarAsync(default);
        var invocacion = await nuevo.Set<InvocacionHerramienta>().AsNoTracking().SingleAsync();
        Assert.Equal("COMPLETADA", invocacion.Estado);
        Assert.Equal("LIQUIDADA", invocacion.EstadoReserva);
        Assert.NotNull(invocacion.FechaFin);
        Assert.Null(invocacion.TokenArrendamiento);
        Assert.Single(await nuevo.Set<Artefacto>().Where(a => a.Nombre == "Resultado de herramienta").ToArrayAsync());
        Assert.Single(await nuevo.Set<EventoEjecucion>().Where(e => e.Tipo == "HERRAMIENTA_COMPLETADA").ToArrayAsync());
        Assert.Empty(await reabierto.LeerAsync<ConfirmacionHerramienta>("herramienta", default));
        var repetida = await new MotorHerramientas(new InvocacionHerramientaRepository(nuevo, TimeProvider.System, reabierto),
            [adaptador.Object]).EjecutarAsync(f.Office, pedido, default);
        Assert.Equal(invocacion.Id, repetida.Id);
        adaptador.Verify(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        Assert.Equal(1, despuesCommit ? commit.Fallos : corte.Cortes);
    }

    [OrchestrationPostgresFact]
    public async Task RespuestaModeloConfirmadaSeRecuperaSinOtraLlamadaNiBloqueo()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var diario = archivos.Abrir();
        var billing = await OrquestacionPostgresTests.Billing(f);
        var corte = new CortarConexion(f.Connection);
        await using var db = Db(f, corte);
        var id = Guid.NewGuid();
        var orq = Orquestacion(db, f.Router.Object, diario);
        await orq.Crear(f.Office, f.User, new(id, "Entrega recuperable"), default);
        var llamadas = 0;
        f.Router.Setup(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()))
            .Returns(async (SolicitudRouter s, CancellationToken ct) =>
            {
                llamadas++;
                var router = Router(db, diario);
                var call = await router.IniciarAsync(s, new(billing.Policy, "PRIORIDAD", false, 1),
                    billing.Model with { VentanaContexto = 65536, PrecioEntrada = .001m, PrecioSalida = .001m }, 1, ct);
                var texto = """{"accion":"entregar","texto":"Resultado respaldado"}""";
                await router.FinalizarAsync(call, "COMPLETADA", null,
                    new(100, 50, .00015m) { TextoRespuesta = texto, Auditoria = "{}" }, ct);
                // The model answered and cost committed; persisting its runtime message fails.
                corte.Cuando = c => c.CommandText.Contains("INSERT INTO \"Mensajes\"");
                return new ResultadoRouter(true, call, billing.Model.Id, texto, null, 1);
            });
        var fallo = await Record.ExceptionAsync(() => orq.Procesar(default));
        Assert.True(fallo is not null, string.Join("; ", await f.Db.Set<EventoEjecucion>().AsNoTracking().Select(e => e.Detalle).ToArrayAsync()));
        Assert.True(FallosPersistencia.EsTransitorio(fallo));
        Assert.Equal(1, llamadas);
        await using var nuevo = f.NewDb();
        var restaurado = Orquestacion(nuevo, f.Router.Object, archivos.Abrir());
        await Recuperacion(nuevo, restaurado, archivos.Abrir()).ProcesarAsync(default);
        await restaurado.Procesar(default);
        Assert.Equal(1, llamadas);
        Assert.Equal("EN_REVISION", (await nuevo.Set<Solicitud>().AsNoTracking().SingleAsync()).Estado);
        Assert.Equal("COMPLETADA", (await nuevo.Set<Ejecucion>().AsNoTracking().SingleAsync()).Estado);
        Assert.Equal("LIQUIDADA", (await nuevo.Set<LlamadaModelo>().AsNoTracking().SingleAsync()).EstadoReserva);
        Assert.Single(await nuevo.Set<Mensaje>().Where(m => m.Tipo == "RESPUESTA").ToArrayAsync());
        Assert.Empty(await nuevo.Set<Mensaje>().Where(m => m.Tipo == "BLOQUEO").ToArrayAsync());
    }

    [OrchestrationPostgresFact]
    public async Task VencidasSeCierranSinSolicitudesNuevasYResultadoTardioReconcilia()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO");
        var repo = new InvocacionHerramientaRepository(f.Db, TimeProvider.System, archivos.Abrir());
        var turno = await repo.PrepararAsync(f.Office, pedido,
            new Dictionary<string, IAdaptadorHerramienta> { ["NATIVO_ARTEFACTOS"] = new LecturaArtefactosAdaptador(f.Db) }, default);
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "InvocacionesHerramientas" SET "ArrendamientoHasta"={DateTimeOffset.UtcNow.AddSeconds(-1)} WHERE "Id"={turno.Invocacion.Id}""");
        await using var nuevo = f.NewDb();
        var diario = archivos.Abrir();
        var orq = Orquestacion(nuevo, f.Router.Object, diario);
        await Recuperacion(nuevo, orq, diario).ProcesarAsync(default);
        var vencida = await nuevo.Set<InvocacionHerramienta>().AsNoTracking().SingleAsync();
        Assert.Equal("INCIERTA", vencida.Estado);
        Assert.Equal("ARRENDAMIENTO_VENCIDO", vencida.ErrorCodigo);
        Assert.NotNull(vencida.FechaFin);
        Assert.Equal("INCIERTA", vencida.EstadoReserva);
        var tardio = await new InvocacionHerramientaRepository(nuevo, TimeProvider.System, diario)
            .FinalizarAsync(f.Office, vencida.Id, turno.Token!.Value, new("""{"confirmado":true}""", 0), null, default);
        Assert.Equal("COMPLETADA", tardio.Estado);
        Assert.Equal("LIQUIDADA", tardio.EstadoReserva);
    }


    [OrchestrationPostgresFact]
    public async Task RuntimeReanudaTrasFalloDeConfirmacionSinRepetirModeloNiHerramienta()
        => await RecuperarRuntime(false);

    [OrchestrationPostgresFact]
    public async Task RecuperacionConfirmaResultadoPeroRespetaCancelacionDelUsuario()
        => await RecuperarRuntime(true);

    private static async Task RecuperarRuntime(bool cancelar)
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO");
        await f.Db.Database.ExecuteSqlRawAsync("""UPDATE "Ejecuciones" SET "Estado"='PENDIENTE'""");
        var corte = new CortarConexion(f.Connection);
        await using var db = Db(f, corte);
        var adaptador = new Mock<IAdaptadorHerramienta>();
        adaptador.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adaptador.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), "USD")).Returns(new CotizacionHerramienta(0, "USD"));
        adaptador.Setup(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() =>
            {
                corte.Cuando = c => c.CommandText.Contains("FROM \"InvocacionesHerramientas\"");
                return new ResultadoHerramienta("""{"evidencia":"original"}""", 0);
            });
        var llamadas = 0;
        f.Router.Setup(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new ResultadoRouter(true, null, null,
                ++llamadas == 1 ? JsonSerializer.Serialize(new
                {
                    accion = "herramienta", accionId = pedido.AccionId, parametros = new { }, recursos = pedido.Recursos
                }, new JsonSerializerOptions(JsonSerializerDefaults.Web)) : """{"accion":"entregar","texto":"Informe con evidencia"}""", null, 1));
        var diario = archivos.Abrir();
        var orq = Orquestacion(db, f.Router.Object, diario, adaptador.Object);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => orq.Procesar(default));
        Assert.True(FallosPersistencia.EsTransitorio(error));
        Assert.Equal(1, llamadas);
        await using var nuevo = f.NewDb();
        var restaurado = Orquestacion(nuevo, f.Router.Object, diario, adaptador.Object);
        var solicitud = await nuevo.Set<Solicitud>().AsNoTracking().SingleAsync();
        Assert.NotEqual("BLOQUEADA", solicitud.Estado);
        if (cancelar) await restaurado.Controlar(f.Office, f.User, solicitud.Id, "cancelar", default);
        await Recuperacion(nuevo, restaurado, diario).ProcesarAsync(default);
        await restaurado.Procesar(default);
        Assert.Equal(cancelar ? 1 : 2, llamadas);
        Assert.Equal(cancelar ? "CANCELADA" : "EN_REVISION", (await nuevo.Set<Solicitud>().AsNoTracking().SingleAsync()).Estado);
        Assert.Equal(cancelar ? "CANCELADA" : "COMPLETADA", (await nuevo.Set<Ejecucion>().AsNoTracking().SingleAsync()).Estado);
        var invocacion = await nuevo.Set<InvocacionHerramienta>().AsNoTracking().SingleAsync();
        Assert.Equal("COMPLETADA", invocacion.Estado);
        Assert.NotNull(invocacion.FechaFin);
        Assert.Equal("LIQUIDADA", invocacion.EstadoReserva);
        Assert.Empty(await nuevo.Set<Mensaje>().Where(m => m.Tipo == "BLOQUEO").ToArrayAsync());
        Assert.Contains(await nuevo.Set<EventoEjecucion>().ToArrayAsync(), e => e.Detalle!.Contains("PERSISTENCIA_TRANSITORIA"));
        adaptador.Verify(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [OrchestrationPostgresFact]
    public async Task LecturaVencidaRepiteSoloConGarantiaYDentroDeReintentosExistentes()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO");
        var repo = new InvocacionHerramientaRepository(f.Db, TimeProvider.System);
        var adaptador = new LecturaArtefactosAdaptador(f.Db);
        var catalogo = new Dictionary<string, IAdaptadorHerramienta> { [adaptador.Codigo] = adaptador };
        var primera = await repo.PrepararAsync(f.Office, pedido, catalogo, default);
        await f.Db.Database.ExecuteSqlRawAsync("""UPDATE "InvocacionesHerramientas" SET "ArrendamientoHasta"=now()-interval '1 second'""");
        await repo.RecuperarAsync(f.Office, default);
        var segunda = await repo.PrepararAsync(f.Office, pedido, catalogo, default);
        Assert.NotNull(segunda.Token);
        Assert.NotEqual(primera.Token, segunda.Token);
        await f.Db.Database.ExecuteSqlRawAsync("""UPDATE "InvocacionesHerramientas" SET "ArrendamientoHasta"=now()-interval '1 second'""");
        await repo.RecuperarAsync(f.Office, default);
        var agotada = await repo.PrepararAsync(f.Office, pedido, catalogo, default);
        Assert.Null(agotada.Token);
        Assert.Equal("INCIERTA", agotada.Invocacion.Estado);
        Assert.Single(await f.Db.Set<InvocacionHerramienta>().ToArrayAsync());
        Assert.Single(await f.Db.Set<EventoEjecucion>().Where(e => e.Tipo == "HERRAMIENTA_REINTENTO").ToArrayAsync());
    }

    [OrchestrationPostgresFact]
    public async Task EscrituraSinResultadoNoSeRepiteAunqueAdaptadorPermitaLecturas()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO");
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "AccionesHerramientas" SET "ClaseEfecto"='ESCRITURA' WHERE "Id"={pedido.AccionId}""");
        var repo = new InvocacionHerramientaRepository(f.Db, TimeProvider.System);
        var adaptador = new Mock<IAdaptadorHerramienta>();
        adaptador.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adaptador.SetupGet(x => x.PermiteRepetirLectura).Returns(true);
        adaptador.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), "USD")).Returns(new CotizacionHerramienta(0, "USD"));
        var catalogo = new Dictionary<string, IAdaptadorHerramienta> { [adaptador.Object.Codigo] = adaptador.Object };
        await repo.PrepararAsync(f.Office, pedido, catalogo, default);
        await f.Db.Database.ExecuteSqlRawAsync("""UPDATE "InvocacionesHerramientas" SET "ArrendamientoHasta"=now()-interval '1 second'""");
        var recuperada = await new MotorHerramientas(repo, [adaptador.Object]).EjecutarAsync(f.Office, pedido, default);
        Assert.Equal("INCIERTA", recuperada.Estado);
        Assert.NotNull(recuperada.FechaFin);
        adaptador.Verify(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [OrchestrationPostgresFact]
    public async Task ConsumoYRespuestaSeLiquidaranUnaVezTrasPerdidaDeConexion()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO");
        var billing = await OrquestacionPostgresTests.Billing(f);
        var token = Guid.NewGuid();
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "TokenArrendamiento"={token},"ArrendamientoHasta"={DateTimeOffset.UtcNow.AddMinutes(5)} WHERE "Id"={pedido.EjecucionId}""");
        var corte = new CortarConexion(f.Connection);
        await using var db = Db(f, corte);
        var diario = archivos.Abrir();
        var repo = Router(db, diario);
        var s = new SolicitudRouter(f.Office, pedido.EjecucionId, "Entrada", 100, ["TEXTO"], [billing.Model.Credencial.Id],
            TokenProcesamiento: token, ClaveOperacion: "modelo:" + pedido.EjecucionId + ":1");
        var id = await repo.IniciarAsync(s, new(billing.Policy, "PRIORIDAD", false, 1), billing.Model, 1, default);
        corte.Cuando = c => c.CommandText.Contains("FROM \"LlamadasModelo\"");
        var consumo = new ConsumoRouter(10, 10, .02m) { TextoRespuesta = """{"accion":"esperar","texto":"Confirmado"}""", Auditoria = "{}" };
        var error = await Assert.ThrowsAnyAsync<Exception>(() => repo.FinalizarAsync(id, "COMPLETADA", null, consumo, default));
        Assert.True(FallosPersistencia.EsTransitorio(error));
        await using var nuevo = f.NewDb();
        var orq = Orquestacion(nuevo, f.Router.Object, archivos.Abrir());
        await Recuperacion(nuevo, orq, archivos.Abrir()).ProcesarAsync(default);
        await Router(nuevo, archivos.Abrir()).FinalizarAsync(id, "COMPLETADA", null, consumo, default);
        var llamada = await nuevo.Set<LlamadaModelo>().AsNoTracking().SingleAsync();
        Assert.Equal("LIQUIDADA", llamada.EstadoReserva);
        Assert.Equal(.02m, llamada.CostoTotal);
        Assert.Single(await nuevo.Set<EventoEjecucion>().Where(e => e.Tipo == "CONSUMO_MODELO").ToArrayAsync());
        var evidencia = Assert.Single(await nuevo.Set<Artefacto>().Where(a => a.Nombre == "respuesta-modelo:" + id).ToArrayAsync());
        Assert.Equal(JsonOperacion.Hash(evidencia.Ubicacion[5..]), evidencia.HashContenido);
        Assert.Throws<Nagaira.Office.Features.Shared.Domain.DomainValidationException>(() => evidencia.DarDeBaja(DateTimeOffset.UtcNow));
    }


    [OrchestrationPostgresFact]
    public async Task TurnoAbandonadoSinLlamadasReanudaSinCobrarTiempoDeCaida()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var diario = archivos.Abrir();
        var id = Guid.NewGuid();
        await f.Repo.Crear(f.Office, f.User, new(id, "Trabajo tras caida"), default);
        var e = await f.Db.Set<Ejecucion>().AsNoTracking().SingleAsync();
        var inicio = DateTimeOffset.UtcNow.AddHours(-2);
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='EN_CURSO',"TokenArrendamiento"={Guid.NewGuid()},"ArrendamientoHasta"={inicio.AddMinutes(5)} WHERE "Id"={e.Id}""");
        f.Db.Add(EventoEjecucion.Crear(new(e.Id, "INICIO", "Turno anterior"), inicio));
        await f.Db.SaveChangesAsync();
        f.Respond(_ => Task.FromResult(new Nagaira.Office.Features.Orquestacion.Domain.DecisionAgente("entregar", Texto: "Resultado")));
        var orq = Orquestacion(f.Db, f.Router.Object, diario);
        await orq.Procesar(default);
        Assert.Equal(1, f.Calls);
        Assert.Equal("EN_REVISION", (await f.Db.Set<Solicitud>().AsNoTracking().SingleAsync()).Estado);
        Assert.Empty(await f.Db.Set<Mensaje>().Where(m => m.Tipo == "BLOQUEO").ToArrayAsync());
    }

    [OrchestrationPostgresFact]
    public async Task ReciboConOperacionInexistenteNoDetieneTrabajoIndependiente()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var diario = archivos.Abrir();
        var inexistente = Guid.NewGuid();
        await diario.GuardarAsync("herramienta", inexistente,
            new ConfirmacionHerramienta(f.Office, Guid.NewGuid(), new("{}", 0), null), default);
        var orq = Orquestacion(f.Db, f.Router.Object, diario);
        var id = Guid.NewGuid();
        await orq.Crear(f.Office, f.User, new(id, "Trabajo independiente"), default);
        f.Respond(_ => Task.FromResult(new Nagaira.Office.Features.Orquestacion.Domain.DecisionAgente("entregar", Texto: "Resultado")));
        await Recuperacion(f.Db, orq, diario).ProcesarAsync(default);
        await orq.Procesar(default);
        Assert.Equal("EN_REVISION", (await f.Db.Set<Solicitud>().AsNoTracking().SingleAsync()).Estado);
        Assert.Single(await diario.LeerAsync<ConfirmacionHerramienta>("herramienta", default));
    }


    [OrchestrationPostgresFact]
    public async Task TimeoutRealAlLeerInvocacionConservaResultadoYConfirmaAlLiberarEspera()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO");
        var diario = archivos.Abrir();
        var repo = new InvocacionHerramientaRepository(f.Db, TimeProvider.System, diario);
        var turno = await repo.PrepararAsync(f.Office, pedido,
            new Dictionary<string, IAdaptadorHerramienta> { ["NATIVO_ARTEFACTOS"] = new LecturaArtefactosAdaptador(f.Db) }, default);
        await using (var bloqueo = new NpgsqlConnection(f.Connection))
        {
            await bloqueo.OpenAsync();
            await using var tx = await bloqueo.BeginTransactionAsync();
            await using var bloquear = new NpgsqlCommand("""LOCK TABLE "InvocacionesHerramientas" IN ACCESS EXCLUSIVE MODE""", bloqueo, tx);
            await bloquear.ExecuteNonQueryAsync();
            await using var afectado = f.NewDb();
            afectado.Database.SetCommandTimeout(1); // Fault injection only; production timeout is unchanged.
            var fallido = new InvocacionHerramientaRepository(afectado, TimeProvider.System, diario);
            var error = await Assert.ThrowsAnyAsync<Exception>(() => fallido.FinalizarAsync(f.Office, turno.Invocacion.Id,
                turno.Token!.Value, new("""{"evidencia":"respuesta conservada"}""", 0), null, default));
            Assert.True(FallosPersistencia.EsTransitorio(error));
            Assert.Contains("TimeoutException", FallosPersistencia.Describir(error));
            Assert.Single(await diario.LeerAsync<ConfirmacionHerramienta>("herramienta", default));
            await tx.RollbackAsync();
        }
        await using var nuevo = f.NewDb();
        var orq = Orquestacion(nuevo, f.Router.Object, diario);
        await Recuperacion(nuevo, orq, diario).ProcesarAsync(default);
        var recuperada = await nuevo.Set<InvocacionHerramienta>().AsNoTracking().SingleAsync();
        Assert.Equal("COMPLETADA", recuperada.Estado);
        Assert.Equal("LIQUIDADA", recuperada.EstadoReserva);
        Assert.NotNull(recuperada.ResultadoArtefactoId);
    }

    [Fact]
    public async Task RecibosDeTurnosDistintosNoSeSobrescribenNiSeBorranEntreSi()
    {
        using var archivos = new Diario();
        var diario = archivos.Abrir();
        var id = Guid.NewGuid();
        var primero = new InterrupcionPersistencia(id, Guid.NewGuid(), DateTimeOffset.UtcNow, "primero");
        var segundo = new InterrupcionPersistencia(id, Guid.NewGuid(), DateTimeOffset.UtcNow, "segundo");
        await diario.GuardarAsync("interrupcion", id, primero, default);
        await diario.GuardarAsync("interrupcion", id, segundo, default);
        diario.Confirmar("interrupcion", id, primero);
        var pendiente = Assert.Single(await archivos.Abrir().LeerAsync<InterrupcionPersistencia>("interrupcion", default));
        Assert.Equal(segundo.Token, pendiente.Contenido.Token);
    }


    [OrchestrationPostgresFact]
    public async Task ReservaHerramientaConCommitSinConfirmacionSeReanudaSinEfectosDuplicados()
        => await ReservaHerramientaNoEnviada(true);

    [OrchestrationPostgresFact]
    public async Task ReservaHerramientaRevertidaNoDejaReciboHuerfano()
        => await ReservaHerramientaNoEnviada(false);

    private static async Task ReservaHerramientaNoEnviada(bool commitConfirmado)
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO");
        var commit = new PerderConfirmacionCommit { Activo = commitConfirmado };
        var corte = new CortarConexion(f.Connection);
        if (!commitConfirmado) corte.Cuando = c => c.CommandText.Contains("INSERT INTO \"InvocacionesHerramientas\"");
        await using var db = Db(f, commit, corte);
        var diario = archivos.Abrir();
        var adaptador = new Mock<IAdaptadorHerramienta>();
        adaptador.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adaptador.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), "USD")).Returns(new CotizacionHerramienta(0, "USD"));
        adaptador.Setup(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResultadoHerramienta("{}", 0));
        var repo = new InvocacionHerramientaRepository(db, TimeProvider.System, diario);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => repo.PrepararAsync(f.Office, pedido,
            new Dictionary<string, IAdaptadorHerramienta> { [adaptador.Object.Codigo] = adaptador.Object }, default));
        Assert.True(FallosPersistencia.EsTransitorio(error));
        await using var nuevo = f.NewDb();
        var orq = Orquestacion(nuevo, f.Router.Object, diario, adaptador.Object);
        await Recuperacion(nuevo, orq, diario).ProcesarAsync(default);
        Assert.Empty(await diario.LeerAsync<ConfirmacionHerramienta>("herramienta", default));
        var resultado = await new MotorHerramientas(new InvocacionHerramientaRepository(nuevo, TimeProvider.System, diario),
            [adaptador.Object]).EjecutarAsync(f.Office, pedido, default);
        Assert.Equal("COMPLETADA", resultado.Estado);
        Assert.Single(await nuevo.Set<InvocacionHerramienta>().AsNoTracking().ToArrayAsync());
        adaptador.Verify(x => x.EjecutarAsync(It.IsAny<ContextoHerramienta>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [OrchestrationPostgresFact]
    public async Task ReservaModeloNoEnviadaNoBloqueaCicloNiConsumePresupuestoDeLlamadas()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        using var archivos = new Diario();
        var diario = archivos.Abrir();
        var billing = await OrquestacionPostgresTests.Billing(f);
        var commit = new PerderConfirmacionCommit();
        await using var db = Db(f, commit);
        var orq = Orquestacion(db, f.Router.Object, diario);
        var id = Guid.NewGuid();
        await orq.Crear(f.Office, f.User, new(id, "Recuperar reserva"), default);
        var enviadas = 0;
        var intentos = 0;
        OfficeDbContext actual = db;
        f.Router.Setup(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()))
            .Returns(async (SolicitudRouter s, CancellationToken ct) =>
            {
                if (++intentos == 1) commit.Activo = true;
                var router = Router(actual, diario);
                var call = await router.IniciarAsync(s, new(billing.Policy, "PRIORIDAD", false, 1),
                    billing.Model with { VentanaContexto = 65536, PrecioEntrada = .001m, PrecioSalida = .001m }, 1, ct);
                enviadas++;
                var texto = """{"accion":"entregar","texto":"Resultado confirmado"}""";
                await router.FinalizarAsync(call, "COMPLETADA", null, new(100, 50, .00015m) { TextoRespuesta = texto }, ct);
                return new ResultadoRouter(true, call, billing.Model.Id, texto, null, 1);
            });
        var error = await Assert.ThrowsAnyAsync<Exception>(() => orq.Procesar(default));
        Assert.True(FallosPersistencia.EsTransitorio(error));
        Assert.Equal(0, enviadas);
        await using var nuevo = f.NewDb();
        actual = nuevo;
        var restaurado = Orquestacion(nuevo, f.Router.Object, archivos.Abrir());
        await Recuperacion(nuevo, restaurado, archivos.Abrir()).ProcesarAsync(default);
        await restaurado.Procesar(default);
        Assert.Equal(1, enviadas);
        Assert.Equal("EN_REVISION", (await nuevo.Set<Solicitud>().AsNoTracking().SingleAsync()).Estado);
        var llamadas = await nuevo.Set<LlamadaModelo>().AsNoTracking().ToArrayAsync();
        Assert.Equal(2, llamadas.Length);
        Assert.Equal(0m, Assert.Single(llamadas, l => l.ErrorCodigo == "MODELO_NO_ENVIADO").CostoTotal);
        Assert.All(llamadas, l => Assert.Equal("LIQUIDADA", l.EstadoReserva));
    }

    [Fact]
    public void SoloFallosTransitoriosDePersistenciaSeRecuperanAutomaticamente()
    {
        Assert.True(FallosPersistencia.EsTransitorio(new InvalidOperationException("wrapper", new NpgsqlException("red", new TimeoutException()))));
        Assert.False(FallosPersistencia.EsTransitorio(new InvalidOperationException("Error de programacion")));
        Assert.False(FallosPersistencia.EsTransitorio(new PostgresException("schema", "ERROR", "ERROR", "42P01")));
        Assert.DoesNotContain("password", FallosPersistencia.Describir(new NpgsqlException("password=secreto", new TimeoutException())));
    }
}
