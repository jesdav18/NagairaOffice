using Nagaira.Office.Features.AgentRuntime.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Npgsql;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Orquestacion.Infrastructure;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Usuarios.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Mensajes.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;

namespace Nagaira.Office.Tests.Router;

public sealed class OrchestrationPostgresFactAttribute : FactAttribute
{
    public OrchestrationPostgresFactAttribute() { if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("NAGAIRA_ORCHESTRATION_TEST"))) Skip = "Requires isolated PostgreSQL test connection."; }
}
public sealed class OrquestacionPostgresTests
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    internal sealed class Scope : IAsyncDisposable
    {
        public string Schema = "orchestration_test_" + Guid.NewGuid().ToString("N");
        public string Connection = "";
        public OfficeDbContext Db = null!;
        public Mock<IRouterAppService> Router = new();
        public OrquestacionRepository Repo = null!;
        public Guid Office, User, Coordinator, Member, Reviewer;
        public int Calls;
        public OfficeDbContext NewDb() => new(new DbContextOptionsBuilder<OfficeDbContext>().UseNpgsql(Connection).Options);
        internal static RuntimeAgentes CrearRuntime(OfficeDbContext db, IRouterAppService router)
            => new(router, new MotorHerramientas(new InvocacionHerramientaRepository(db, TimeProvider.System), [new LecturaArtefactosAdaptador(db)]));

        public OrquestacionRepository NewRepo(OfficeDbContext db) => new(db, new IntegridadGrafoTareas(new IntegridadRepository(db)), Options.Create(new CatalogoOptions()), TimeProvider.System, CrearRuntime(db, Router.Object));
        public static async Task<Scope> Create(Func<NpgsqlConnection, Task>? beforeV021 = null)
        {
            var f = new Scope(); var original = Environment.GetEnvironmentVariable("NAGAIRA_ORCHESTRATION_TEST")!;
            await using (var con = new NpgsqlConnection(original)) { await con.OpenAsync(); await using var cmd = new NpgsqlCommand("CREATE SCHEMA " + f.Schema, con); await cmd.ExecuteNonQueryAsync(); }
            f.Connection = new NpgsqlConnectionStringBuilder(original) { SearchPath = f.Schema, IncludeErrorDetail = true }.ConnectionString;
            f.Db = f.NewDb(); f.Repo = f.NewRepo(f.Db);
            var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "Nagaira.Office.sln"))) root = root.Parent;
            foreach (var number in new[] { "V002__", "V003__", "V004__", "V005__", "V006__", "V013__", "V017__", "V018__", "V021__" })
            {
                var path = Directory.GetFiles(Path.Combine(root!.FullName, "database/versions"), number + "*.sql").Single();
                await using var migrationConnection = new NpgsqlConnection(f.Connection);
                await migrationConnection.OpenAsync();
                if (number == "V021__" && beforeV021 is not null)
                {
                    await beforeV021(migrationConnection);
                }
                await using var migrationCommand = new NpgsqlCommand(await File.ReadAllTextAsync(path), migrationConnection);
                await migrationCommand.ExecuteNonQueryAsync();
            }
            var now = DateTimeOffset.UtcNow;
            var office = Oficina.Crear("Oficina generica", null, now); var user = Usuario.Crear(new("Usuario", "test@example.invalid", "test"), now);
            f.Db.AddRange(office, user); await f.Db.SaveChangesAsync(); f.Office = office.Id; f.User = user.Id;
            await f.Db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "UsuariosCredenciales" VALUES({user.Id},'test@example.invalid','no-password','test','ADMIN',false)""");
            var agents = new[] { "Coordinador configurable", "Especialista", "Revisor" }.Select(n => Agente.Crear(new(office.Id, null, null, n, "Actividad generica", "GENERAL", "Resuelve segun instrucciones"), now)).ToArray(); f.Db.AddRange(agents); await f.Db.SaveChangesAsync();
            f.Coordinator = agents[0].Id; f.Member = agents[1].Id; f.Reviewer = agents[2].Id;
            foreach (var code in new[] { "ORQUESTAR", "EJECUTAR_TAREA", "COMUNICAR", "REVISAR", "ACEPTAR", "SOLICITAR_APROBACION" })
            {
                var permission = Permiso.Crear(new(code, code, null), now); f.Db.Add(permission); await f.Db.SaveChangesAsync();
                foreach (var a in agents) f.Db.Add(AgentePermiso.Crear(new(a.Id, permission.Id, "PERMITIDO", office.Id), now)); await f.Db.SaveChangesAsync();
            }
            await f.Repo.Configurar(f.Office, new(f.Coordinator, Policy()), default);
            return f;
        }
        public static PoliticaOrquestacion Policy() => new() { Codigo = "TEST", Nombre = "Prueba", MaxDelegaciones = 10, MaxLlamadasPorSolicitud = 30, MaxTokensSalidaPorLlamada = 1024, MaxTokensTotalesPorSolicitud = 1000000, PresupuestoMaximoPorSolicitud = 10, MonedaPresupuesto = "USD", TiempoMaximoProcesamientoSegundos = 600, MaxEjecucionesConcurrentesPorSolicitud = 3, MaxEjecucionesConcurrentesPorOficina = 4, MaxCorreccionesPorTarea = 2, ModoAceptacionTareas = "USUARIO", ModoAceptacionSolicitud = "USUARIO", ExigirRevisorDistinto = true };
        public void Respond(Func<SolicitudRouter, Task<DecisionAgente>> respond) { Router.Setup(r => r.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>())).Returns(async (SolicitudRouter r, CancellationToken ct) => { Interlocked.Increment(ref Calls); var d = await respond(r); return new ResultadoRouter(true, null, null, JsonSerializer.Serialize(d, Json), null, 1); }); }
        public async ValueTask DisposeAsync() { await Db.DisposeAsync(); await using var con = new NpgsqlConnection(Environment.GetEnvironmentVariable("NAGAIRA_ORCHESTRATION_TEST")); await con.OpenAsync(); await using var cmd = new NpgsqlCommand("DROP SCHEMA " + Schema + " CASCADE", con); await cmd.ExecuteNonQueryAsync(); }
    }
    [OrchestrationPostgresFact]
    public async Task SolicitudHastaAceptacionSinEquiposParalelos()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid();
        f.Respond(async r =>
        {
            using var input = JsonDocument.Parse(r.Texto); var type = input.RootElement.GetProperty("tipo").GetString();
            if (type == "TAREA") return new("entregar", Texto: "Documento propuesto");
            var tasks = await f.Db.Set<Tarea>().AsNoTracking().Where(t => t.SolicitudId == id).ToArrayAsync();
            if (tasks.Length == 0) return new("delegar", f.Member, Texto: "Analizar objetivo", Criterios: "Conclusiones verificables");
            var confirmadas = input.RootElement.GetProperty("mensajes").EnumerateArray()
                .Where(m => m.GetProperty("tipo").GetString() == "ACCION_CONFIRMADA").ToArray();
            var delegacion = Assert.Single(confirmadas, m => m.GetProperty("contenido").GetProperty("decision").GetProperty("accion").GetString() == "delegar");
            Assert.Equal(tasks[0].Id, delegacion.GetProperty("contenido").GetProperty("decision").GetProperty("tareaId").GetGuid());
            Assert.Equal("APLICADA", delegacion.GetProperty("contenido").GetProperty("resultado").GetString());
            Assert.True(delegacion.TryGetProperty("ejecucionId", out _));
            return tasks.All(t => t.Estado == "ACEPTADA") ? new("entregar", Texto: "Resultado consolidado") : new("esperar", Texto: "Esperar revision");
        });
        await f.Repo.Crear(f.Office, f.User, new(id, "Analizar una actividad cualquiera"), default);
        for (int i = 0; i < 5; i++) await f.Repo.Procesar(default);
        f.Db.ChangeTracker.Clear(); var task = await f.Db.Set<Tarea>().SingleAsync(); Assert.Equal("EN_REVISION", task.Estado);
        Assert.All(await f.Db.Set<Ejecucion>().Where(e => e.Tipo == "TAREA").ToArrayAsync(), e => Assert.Equal("COMPLETADA", e.Estado));
        var taskApproval = await f.Db.Set<Aprobacion>().SingleAsync(a => a.Accion == "ACEPTAR_TAREA");
        await f.Repo.Aprobar(f.Office, f.User, taskApproval.Id, new(true, "Cumple los criterios"), default);
        await f.Repo.Aprobar(f.Office, f.User, taskApproval.Id, new(true, "Cumple los criterios"), default);
        for (int i = 0; i < 4; i++) await f.Repo.Procesar(default);
        f.Db.ChangeTracker.Clear(); var final = await f.Db.Set<Aprobacion>().SingleAsync(a => a.Accion == "ACEPTAR_SOLICITUD");
        Assert.Equal("EN_REVISION", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
        await f.Repo.Aprobar(f.Office, f.User, final.Id, new(true, "Entrega aceptada"), default);
        f.Db.ChangeTracker.Clear(); Assert.Equal("ACEPTADA", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
        Assert.Equal(2, await f.Db.Set<SolicitudAgente>().CountAsync());
        Assert.Equal(0, await f.Db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM "TrabajosOrquestacion" """).SingleAsync());
    }
    [OrchestrationPostgresFact]
    public async Task EliminarOcultaSolicitudConservaHistorialYExigePropietarioYEstadoSeguro()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid();
        await f.Repo.Crear(f.Office, f.User, new(id, "Solicitud eliminable"), default);
        await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Repo.Controlar(f.Office, Guid.NewGuid(), id, "eliminar", default));
        await Assert.ThrowsAsync<DomainValidationException>(() => f.Repo.Controlar(f.Office, f.User, id, "eliminar", default));
        await f.Repo.Controlar(f.Office, f.User, id, "cancelar", default);
        await f.Repo.Controlar(f.Office, f.User, id, "eliminar", default);
        await using var db = f.NewDb();
        Assert.Empty(await db.Set<Conversacion>().ToArrayAsync());
        Assert.Empty(await db.Set<Solicitud>().ToArrayAsync());
        Assert.False((await db.Set<Conversacion>().IgnoreQueryFilters().SingleAsync()).Activo);
        Assert.NotEmpty(await db.Set<Mensaje>().ToArrayAsync());
        Assert.Equal("CANCELADA", (await db.Set<Ejecucion>().SingleAsync()).Estado);
        Assert.Equal("[]", JsonSerializer.Serialize(await f.Repo.Listar(f.Office, f.User, default), Json));
        await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Repo.Detalle(f.Office, f.User, id, default));
        Assert.False(await f.Repo.Procesar(default));
    }
    [OrchestrationPostgresFact]
    public async Task IdempotenciaYMultiplesSolicitudesConcurrentes()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid();
        async Task Create(Guid request) { await using var db = f.NewDb(); await f.NewRepo(db).Crear(f.Office, f.User, new(request, "Mismo objetivo"), default); }
        await Task.WhenAll(Create(id), Create(id), Create(Guid.NewGuid()));
        Assert.Equal(2, await f.Db.Set<Solicitud>().CountAsync()); Assert.Equal(2, await f.Db.Set<Ejecucion>().CountAsync());
        await Assert.ThrowsAsync<DomainValidationException>(() => f.Repo.Crear(f.Office, f.User, new(id, "Otro objetivo"), default));
        await Assert.ThrowsAsync<ResourceNotFoundException>(() => f.Repo.Detalle(f.Office, Guid.NewGuid(), id, default));
    }
    [OrchestrationPostgresFact]
    public async Task PausaReanudaSinRepetirRespuestaYCancelacionNoAcepta()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid(); await f.Repo.Crear(f.Office, f.User, new(id, "Trabajo pausable"), default);
        f.Respond(async r => { await using var db = f.NewDb(); await f.NewRepo(db).Controlar(f.Office, f.User, id, "pausar", default); return new("entregar", Texto: "Resultado guardado"); });
        await f.Repo.Procesar(default); f.Db.ChangeTracker.Clear(); Assert.Equal("PAUSADA", (await f.Db.Set<Ejecucion>().SingleAsync()).Estado);
        await f.Repo.Controlar(f.Office, f.User, id, "reanudar", default); await f.Repo.Procesar(default);
        // The resumed response is re-evaluated if the request version changed, but never calls the same execution again.
        Assert.Equal(1, f.Calls);
        await f.Repo.Controlar(f.Office, f.User, id, "cancelar", default); await f.Repo.Procesar(default);
        f.Db.ChangeTracker.Clear(); Assert.Equal("CANCELADA", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
    }
    [OrchestrationPostgresFact]
    public async Task ComunicacionDirectaEntreAgentesSinSolicitudNiTarea()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid();
        f.Respond(r => Task.FromResult(f.Calls == 1 ? new DecisionAgente("comunicar", f.Member, Texto: "Consulta directa") : new("responder", Texto: "Respuesta del especialista")));
        await f.Repo.Directo(f.Office, f.User, new(id, f.Coordinator, "Contacta a otro agente"), default);
        await f.Repo.Procesar(default); await f.Repo.Procesar(default);
        Assert.Equal(0, await f.Db.Set<Solicitud>().CountAsync()); Assert.Equal(0, await f.Db.Set<Tarea>().CountAsync());
        Assert.Equal(2, f.Calls); Assert.True(await f.Db.Set<Mensaje>().AnyAsync(m => m.AgenteEmisorId == f.Coordinator && m.AgenteDestinatarioId == f.Member));
        Assert.True(await f.Db.Set<Mensaje>().AnyAsync(m => m.AgenteEmisorId == f.Member && m.AgenteDestinatarioId == f.Coordinator && m.Contenido == "Respuesta del especialista"));
    }
    [OrchestrationPostgresFact]
    public async Task PermisoRevocadoImpideLlamada()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid(); await f.Repo.Crear(f.Office, f.User, new(id, "Objetivo"), default);
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "AgentesPermisos" SET "NivelAutorizacion"='PROHIBIDO' WHERE "AgenteId"={f.Coordinator}""");
        f.Respond(r => Task.FromResult(new DecisionAgente("entregar", Texto: "No debe ejecutarse")));
        await f.Repo.Procesar(default); Assert.Equal(0, f.Calls); f.Db.ChangeTracker.Clear(); Assert.Equal("BLOQUEADA", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
    }
    [OrchestrationPostgresFact]
    public async Task DosTrabajadoresNoDuplicanLaMismaEjecucion()
    {
        await using var f = await Scope.Create(); await f.Repo.Crear(f.Office, f.User, new(Guid.NewGuid(), "Objetivo"), default);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Respond(async r => { entered.SetResult(); await release.Task; return new("entregar", Texto: "Resultado"); });
        await using var db1 = f.NewDb(); await using var db2 = f.NewDb(); var first = f.NewRepo(db1).Procesar(default); await entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.False(await f.NewRepo(db2).Procesar(default)); release.SetResult(); await first; Assert.Equal(1, f.Calls);
    }
    [OrchestrationPostgresFact]
    public async Task CorreccionTrasRechazoConservaEntregablesYLimite()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid(); int produced = 0;
        var policy = Scope.Policy(); policy.MaxCorreccionesPorTarea = 1; await f.Repo.Configurar(f.Office, new(f.Coordinator, policy), default);
        f.Respond(async r =>
        {
            using var input = JsonDocument.Parse(r.Texto);
            if (input.RootElement.GetProperty("tipo").GetString() == "TAREA") { produced++; return new("entregar", Texto: "Version " + produced); }
            var t = await f.Db.Set<Tarea>().AsNoTracking().SingleOrDefaultAsync();
            if (t is null) return new("delegar", f.Member, Texto: "Crear propuesta", Criterios: "Completa");
            if (t.Estado == "REQUIERE_CAMBIOS") return new("corregir", TareaId: t.Id, Texto: "Resolver observaciones");
            return new("esperar", Texto: "Esperando revision");
        });
        await f.Repo.Crear(f.Office, f.User, new(id, "Propuesta revisable"), default); for (int i = 0; i < 5; i++) await f.Repo.Procesar(default);
        var a = await f.Db.Set<Aprobacion>().AsNoTracking().SingleAsync(); await f.Repo.Aprobar(f.Office, f.User, a.Id, new(false, "Falta detalle"), default);
        for (int i = 0; i < 5; i++) await f.Repo.Procesar(default);
        Assert.Equal(2, produced); Assert.Equal(2, await f.Db.Set<Nagaira.Office.Features.Artefactos.Domain.Entities.Artefacto>().CountAsync());
        f.Db.ChangeTracker.Clear(); Assert.Equal("RECHAZADA", (await f.Db.Set<Aprobacion>().SingleAsync(x => x.Id == a.Id)).Estado);
        Assert.Equal("EN_REVISION", (await f.Db.Set<Tarea>().SingleAsync()).Estado);
        var second = await f.Db.Set<Aprobacion>().AsNoTracking().SingleAsync(x => x.Estado == "PENDIENTE");
        await f.Repo.Aprobar(f.Office, f.User, second.Id, new(false, "Aun incompleto"), default);
        for (int i = 0; i < 3; i++) await f.Repo.Procesar(default);
        f.Db.ChangeTracker.Clear(); Assert.Equal(2, produced); Assert.Equal("BLOQUEADA", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
    }
    internal static async Task<(CandidatoModelo Model, Guid Policy)> Billing(Scope f)
    {
        var now = DateTimeOffset.UtcNow;
        var provider = Nagaira.Office.Features.Proveedores.Domain.Entities.Proveedor.Crear(new("Test", "TEST", "https://example.invalid"), now); f.Db.Add(provider); await f.Db.SaveChangesAsync();
        var credential = Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities.ProveedorCredencial.Crear(new(provider.Id, f.Office, "Test", "env:TEST_SECRET"), now);
        var model = Nagaira.Office.Features.Modelos.Domain.Entities.Modelo.Crear(new(provider.Id, "Test", null, "test", 1, 1, 4096, 1024, 1, null, "MANUAL", "USD", 1000), now);
        var policy = Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities.PoliticaEnrutamiento.Crear(new("Test", null, "PRIORIDAD", false, 1), now);
        f.Db.AddRange(credential, model, policy); await f.Db.SaveChangesAsync();
        return (new(model.Id, provider.Id, "TEST", "https://example.invalid", "test", true, true, 1, true, new HashSet<string> { "TEXTO" }, 1024, 1, 1, 1, "USD", 1000, new(credential.Id, f.Office, provider.Id, "env:TEST_SECRET"), 4096), policy.Id);
    }
    [OrchestrationPostgresFact]
    public async Task ReservasConcurrentesNoExcedenPresupuestoYRecuperacionNoReenvia()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid(); await f.Repo.Crear(f.Office, f.User, new(id, "Presupuesto"), default);
        var billing = await Billing(f); var e = await f.Db.Set<Ejecucion>().AsNoTracking().SingleAsync(); var token = Guid.NewGuid();
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='EN_CURSO',"TokenArrendamiento"={token},"ArrendamientoHasta"={DateTimeOffset.UtcNow.AddMinutes(5)} WHERE "Id"={e.Id}""");
        var budgetPolicy = await f.Db.Set<PoliticaOrquestacion>().SingleAsync();
        budgetPolicy.PresupuestoMaximoPorSolicitud = 2.7m;
        await f.Db.SaveChangesAsync();
        async Task<bool> Reserve(int attempt)
        {
            await using var db = f.NewDb(); var call = Nagaira.Office.Features.LlamadasModelo.Domain.Entities.LlamadaModelo.Crear(new(f.Office, e.Id, billing.Model.Id, billing.Model.ProveedorId, billing.Model.Credencial.Id, billing.Policy, "TEST", attempt, "EN_CURSO", null, null, null, .001m, .001m, "USD", null, null), DateTimeOffset.UtcNow);
            try { await new PresupuestoOrquestacion(db).Iniciar(call, new(f.Office, e.Id, "x", 1024, ["TEXTO"], [billing.Model.Credencial.Id], TokenProcesamiento: token), billing.Model, default); return true; } catch (DomainValidationException) { return false; }
        }
        var results = await Task.WhenAll(Reserve(1), Reserve(2), Reserve(3)); Assert.Equal(2, results.Count(x => x));
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "ArrendamientoHasta"={DateTimeOffset.UtcNow.AddMinutes(-1)} WHERE "Id"={e.Id}""");
        f.Respond(r => Task.FromResult(new DecisionAgente("entregar", Texto: "No reenviar")));
        await f.Repo.Procesar(default); f.Db.ChangeTracker.Clear(); Assert.Equal(0, f.Calls); Assert.Equal("INCIERTA", (await f.Db.Set<Ejecucion>().SingleAsync()).Estado);
        await Assert.ThrowsAsync<DomainValidationException>(() => f.Repo.Controlar(f.Office, f.User, id, "reanudar", default));
    }
    [OrchestrationPostgresFact]
    public async Task RecuperaAntesDelEnvioSinDuplicarYRespetaLimiteDeConcurrencia()
    {
        await using var f = await Scope.Create(); var p = Scope.Policy(); p.MaxEjecucionesConcurrentesPorOficina = 1; await f.Repo.Configurar(f.Office, new(f.Coordinator, p), default);
        await f.Repo.Crear(f.Office, f.User, new(Guid.NewGuid(), "Primera"), default); await f.Repo.Crear(f.Office, f.User, new(Guid.NewGuid(), "Segunda"), default);
        var e = await f.Db.Set<Ejecucion>().AsNoTracking().OrderBy(x => x.FechaHoraInicio).FirstAsync();
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='EN_CURSO',"TokenArrendamiento"={Guid.NewGuid()},"ArrendamientoHasta"={DateTimeOffset.UtcNow.AddMinutes(-1)} WHERE "Id"={e.Id}""");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously); var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        f.Respond(async r => { entered.TrySetResult(); await release.Task; return new("entregar", Texto: "Resultado"); });
        await using var db1 = f.NewDb(); await using var db2 = f.NewDb(); var run = f.NewRepo(db1).Procesar(default); await entered.Task.WaitAsync(TimeSpan.FromSeconds(30));
        Assert.False(await f.NewRepo(db2).Procesar(default)); release.SetResult(); await run; Assert.Equal(1, f.Calls);
        Assert.Equal(2, await f.Db.Set<Solicitud>().CountAsync());
    }
    [OrchestrationPostgresFact]
    public async Task AutorizacionGenericaNoAceptaSolicitudNiEjecutaAccion()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid(); await f.Repo.Crear(f.Office, f.User, new(id, "Necesito autorizacion"), default);
        f.Respond(r => Task.FromResult(new DecisionAgente("solicitar_aprobacion", Texto: "Publicar documento X en destino Y", AccionAutorizada: "PUBLICAR_DOCUMENTO")));
        await f.Repo.Procesar(default); var approval = await f.Db.Set<Aprobacion>().AsNoTracking().SingleAsync();
        await f.Repo.Aprobar(f.Office, f.User, approval.Id, new(true, "Autorizo este alcance"), default);
        f.Db.ChangeTracker.Clear(); Assert.Equal("EN_CURSO", (await f.Db.Set<Solicitud>().SingleAsync()).Estado); Assert.Null(approval.ArtefactoId); Assert.Equal(1, f.Calls);
    }

    [OrchestrationPostgresFact]
    public async Task MigraLegacySinPerderTextoNiAcreditarAceptacionYRetiroRequiereConfirmacion()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid(); var step = Guid.NewGuid();
        var e = Ejecucion.Crear(new(f.Office, f.Member, null, "COMPLETADA", null, null, DateTimeOffset.UtcNow.AddSeconds(1)), DateTimeOffset.UtcNow); f.Db.Add(e); await f.Db.SaveChangesAsync();
        var config = JsonSerializer.Serialize(new { CoordinadorId = f.Coordinator, Miembros = new[] { new { AgenteId = f.Member, Funcion = "Funcion historica" } }, MaxDelegaciones = 4, MaxTokensSalida = 2048 });
        var team = "{\"Configuracion\":" + config + ",\"Agentes\":" + JsonSerializer.Serialize(await f.Db.Set<Agente>().Where(a => a.Id == f.Coordinator || a.Id == f.Member).Select(a => new { a.Id, a.Nombre, a.Instrucciones }).ToArrayAsync()) + "}";
        var taskJson = JsonSerializer.Serialize(new { tarea = "Encargo original", criterios = "Validacion" });
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""INSERT INTO "EquiposOrquestacion" ("OficinaId","Configuracion") VALUES({f.Office},{config}); INSERT INTO "TrabajosOrquestacion" ("Id","OficinaId","UsuarioId","Objetivo","Equipo","Estado","Resultado") VALUES({id},{f.Office},{f.User},'Objetivo original',{team},'COMPLETADA','Resultado original'); INSERT INTO "PasosOrquestacion" ("Id","TrabajoId","Orden","AgenteId","Nombre","Tipo","Solicitud","Respuesta","Estado","EjecucionId") VALUES({step},{id},1,{f.Member},'Nombre historico','TAREA',{taskJson},'Respuesta original','COMPLETADA',{e.Id});""");
        var root = new DirectoryInfo(AppContext.BaseDirectory); while (root is not null && !File.Exists(Path.Combine(root.FullName, "Nagaira.Office.sln"))) root = root.Parent;
        var script = await File.ReadAllTextAsync(Path.Combine(root!.FullName, "database/versions/V019__migrar_orquestacion_al_er.sql"));
        await f.Db.Database.ExecuteSqlRawAsync(script); await f.Db.Database.ExecuteSqlRawAsync(script);
        f.Db.ChangeTracker.Clear(); var request = await f.Db.Set<Solicitud>().SingleAsync(x => x.Id == id); Assert.Equal("EN_REVISION", request.Estado); Assert.Equal("Objetivo original", request.Descripcion);
        Assert.Equal("EN_REVISION", (await f.Db.Set<Tarea>().SingleAsync()).Estado); Assert.Equal(0, await f.Db.Set<Aprobacion>().CountAsync());
        Assert.Equal(3, await f.Db.Set<Nagaira.Office.Features.Artefactos.Domain.Entities.Artefacto>().CountAsync(a => a.Tipo == "MIGRACION_ORQUESTACION"));
        Assert.True(await f.Db.Set<Mensaje>().AnyAsync(m => m.Contenido == "Respuesta original"));
        var drop = await File.ReadAllTextAsync(Path.Combine(root.FullName, "database/versions/V020__retirar_tablas_orquestacion_legacy.sql"));
        await Assert.ThrowsAsync<PostgresException>(() => f.Db.Database.ExecuteSqlRawAsync(drop));
        await f.Db.Database.ExecuteSqlRawAsync("ROLLBACK");
        Assert.Equal(1, await f.Db.Database.SqlQuery<int>($"""SELECT count(*)::int AS "Value" FROM "TrabajosOrquestacion" """).SingleAsync());
    }

    [OrchestrationPostgresFact]
    public async Task RouterRealReservaLiquidaYPermiteAceptacionConProveedorSimulado()
    {
        await using var f = await Scope.Create(); var billing = await Billing(f); var now = DateTimeOffset.UtcNow;
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Modelos" SET "VentanaContexto"=65536,"CostoEntrada"=0.001,"CostoSalida"=0.001 WHERE "Id"={billing.Model.Id}; UPDATE "Oficinas" SET "PoliticaEnrutamientoId"={billing.Policy} WHERE "Id"={f.Office}""");
        var capability = Nagaira.Office.Features.Capacidades.Domain.Entities.Capacidad.Crear(new("Texto", "TEXTO", null), now); f.Db.Add(capability); await f.Db.SaveChangesAsync();
        f.Db.Add(Nagaira.Office.Features.ModelosCapacidades.Domain.Entities.ModeloCapacidad.Crear(new(billing.Model.Id, capability.Id, "MANUAL", now), now));
        f.Db.Add(Nagaira.Office.Features.AgentesModelos.Domain.Entities.AgenteModelo.Crear(new(f.Coordinator, billing.Model.Id, true, 1), now)); await f.Db.SaveChangesAsync();
        var provider = new Mock<IProveedorIa>(); provider.SetupGet(x => x.Codigo).Returns("TEST"); provider.SetupSequence(x => x.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(), It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>())).ReturnsAsync(new RespuestaProveedor("corregir formato", 100, 50)).ReturnsAsync(new RespuestaProveedor(JsonSerializer.Serialize(new DecisionAgente("entregar", Texto: "Entrega simulada con consumo real auditado"), Json), 100, 50));
        var secrets = new Mock<IAlmacenSecretos>(); secrets.Setup(x => x.ResolverAsync(It.IsAny<CredencialRouter>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>())).ReturnsAsync(new Secreto("dummy"));
        var options = Options.Create(new RouterOptions { MonedaComparacion = "USD", TimeoutSegundos = 30, AuditoriaTimeoutSegundos = 30 });
        var repository = new Nagaira.Office.Features.Router.Infrastructure.Persistence.RouterRepository(f.Db, new(f.Db, TimeProvider.System), TimeProvider.System, new(f.Db));
        var selection = new SeleccionModelo(); var attempt = new EjecutorIntento(repository, secrets.Object, [provider.Object], selection, options);
        var router = new RouterAppService(repository, selection, attempt, [provider.Object], secrets.Object, options);
        var engine = new OrquestacionRepository(f.Db, new(new IntegridadRepository(f.Db)), Options.Create(new CatalogoOptions()), TimeProvider.System, Scope.CrearRuntime(f.Db, router));
        var id = Guid.NewGuid(); await engine.Crear(f.Office, f.User, new(id, "Entrega simple"), default); await engine.Procesar(default);
        f.Db.ChangeTracker.Clear(); var calls = await f.Db.Set<Nagaira.Office.Features.LlamadasModelo.Domain.Entities.LlamadaModelo>().ToArrayAsync(); Assert.Equal(2, calls.Length); Assert.Equal(2, calls.Select(x => x.ClaveOperacion).Distinct().Count()); var call = calls[0]; Assert.Equal("LIQUIDADA", call.EstadoReserva); Assert.Equal(100, call.TokensEntrada); Assert.Equal(50, call.TokensSalida); Assert.Equal(.00015m, call.CostoTotal);
        var approval = await f.Db.Set<Aprobacion>().SingleAsync(); await engine.Aprobar(f.Office, f.User, approval.Id, new(true, "Acepto el resultado"), default);
        f.Db.ChangeTracker.Clear(); Assert.Equal("ACEPTADA", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
        provider.Verify(x => x.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(), It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }


    [OrchestrationPostgresFact]
    public async Task RevisionPorAgenteYProhibicionDeAutoaceptacion()
    {
        await using var f = await Scope.Create(); var policy = Scope.Policy(); policy.ModoAceptacionSolicitud = "AGENTE";
        await f.Repo.Configurar(f.Office, new(f.Coordinator, policy), default);
        var id = Guid.NewGuid(); await f.Repo.Crear(f.Office, f.User, new(id, "Entrega con revisor"), default);
        f.Respond(async r => {
            using var input = JsonDocument.Parse(r.Texto);
            if (input.RootElement.GetProperty("tipo").GetString() == "REVISION") {
                var pending = await f.Db.Set<Aprobacion>().AsNoTracking().SingleAsync(x => x.Estado == "PENDIENTE");
                return new("aprobar", AprobacionId: pending.Id, Texto: "Verificado independientemente");
            }
            return new("entregar", f.Reviewer, Texto: "Resultado para revision");
        });
        await f.Repo.Procesar(default);
        var a = await f.Db.Set<Aprobacion>().AsNoTracking().SingleAsync();
        await Assert.ThrowsAsync<DomainValidationException>(() => f.Repo.Aprobar(f.Office, f.User, a.Id, new(true, "No soy el revisor"), default));
        await f.Repo.Procesar(default); f.Db.ChangeTracker.Clear();
        Assert.Equal("ACEPTADA", (await f.Db.Set<Solicitud>().SingleAsync(x => x.Id == id)).Estado);
        var self = Guid.NewGuid(); await f.Repo.Crear(f.Office, f.User, new(self, "No autoaprobar"), default);
        f.Respond(r => Task.FromResult(new DecisionAgente("entregar", f.Coordinator, Texto: "Intento de autoaceptacion")));
        await f.Repo.Procesar(default); f.Db.ChangeTracker.Clear();
        Assert.Equal("BLOQUEADA", (await f.Db.Set<Solicitud>().SingleAsync(x => x.Id == self)).Estado);
        Assert.False(await f.Db.Set<Aprobacion>().AnyAsync(x => x.SolicitudId == self));
    }
    [OrchestrationPostgresFact]
    public async Task AutorizacionDirectaContinuaYCancelacionRetiraPendientes()
    {
        await using var f = await Scope.Create(); var id = Guid.NewGuid();
        f.Respond(r => Task.FromResult(new DecisionAgente("solicitar_aprobacion", Texto: "Consultar documento", AccionAutorizada: "CONSULTAR")));
        await f.Repo.Directo(f.Office, f.User, new(id, f.Member, "Consulta autorizada"), default); await f.Repo.Procesar(default);
        var a = await f.Db.Set<Aprobacion>().AsNoTracking().SingleAsync();
        var detail = JsonSerializer.Serialize(await f.Repo.Detalle(f.Office, f.User, id, default), Json);
        Assert.Contains(a.Id.ToString(), detail);
        await f.Repo.Aprobar(f.Office, f.User, a.Id, new(true, "Solo lectura"), default);
        f.Respond(r => {
            Assert.Contains("Solo lectura", r.Texto);
            return Task.FromResult(new DecisionAgente("responder", Texto: "Autorizacion recibida"));
        });
        await f.Repo.Procesar(default); Assert.Equal(2, f.Calls);
        var second = Guid.NewGuid();
        f.Respond(r => Task.FromResult(new DecisionAgente("solicitar_aprobacion", Texto: "Otra consulta", AccionAutorizada: "CONSULTAR")));
        await f.Repo.Directo(f.Office, f.User, new(second, f.Member, "Consulta cancelable"), default); await f.Repo.Procesar(default);
        await f.Repo.Controlar(f.Office, f.User, second, "cancelar", default);
        f.Db.ChangeTracker.Clear(); Assert.False(await f.Db.Set<Aprobacion>().AnyAsync(x => x.Estado == "PENDIENTE"));
        Assert.Equal(0, await f.Db.Set<Solicitud>().CountAsync()); Assert.Equal(0, await f.Db.Set<Tarea>().CountAsync());
    }

}
