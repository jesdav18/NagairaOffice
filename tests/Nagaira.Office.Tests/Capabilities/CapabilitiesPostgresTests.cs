using Microsoft.EntityFrameworkCore;
using Moq;
using Npgsql;
using Nagaira.Office.Tests.Router;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.CapacidadesConfiguracion.Domain;
using Nagaira.Office.Features.Shared.Application;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class CapabilitiesPostgresTests
{
    [OrchestrationPostgresFact]
    public async Task ConfiguracionPersistidaAisladaConConcurrenciaYRecuperacion()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        var now = DateTimeOffset.UtcNow;
        var otra = Oficina.Crear("Otra oficina", null, now);
        scope.Db.Add(otra);
        await scope.Db.SaveChangesAsync();
        var credential = ProveedorCredencial.Crear(new(null, scope.Office, "Externa", "env:TEST_SECRET"), now);
        scope.Db.Add(credential);
        await scope.Db.SaveChangesAsync();
        var datos = new ConexionHerramientaDatos("externa", "Servicio externo", null, "REST", "{}", credential.Id);
        var access = new Mock<IAccesoCatalogo>();
        var integrity = new IntegridadRepository(scope.Db);
        var rules = new ConexionHerramientaReglas(new IntegridadReferencias(integrity));
        var service = new ConfiguracionAppService<ConexionHerramienta, ConexionHerramientaDatos>(
            new ConfiguracionRepository<ConexionHerramienta>(scope.Db), rules, access.Object,
            new EscrituraTransaccional(scope.Db), TimeProvider.System);
        var id = Guid.NewGuid();
        var created = await service.GuardarAsync(scope.Office, id, new(0, true, datos), default);
        Assert.Equal(id, created.Id);
        Assert.Empty(await service.ListarAsync(otra.Id, default));
        await Assert.ThrowsAsync<DomainValidationException>(() => service.GuardarAsync(otra.Id, Guid.NewGuid(), new(0, true, datos), default));
        Assert.Single(await service.ListarAsync(scope.Office, default));
        await using var left = scope.NewDb();
        await using var right = scope.NewDb();
        var first = await left.Set<ConexionHerramienta>().SingleAsync();
        var stale = await right.Set<ConexionHerramienta>().SingleAsync();
        first.Actualizar(datos with { Nombre = "Primera" }, 1, true, now);
        stale.Actualizar(datos with { Nombre = "Obsoleta" }, 1, true, now);
        await left.SaveChangesAsync();
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => right.SaveChangesAsync());
        await using var recovered = scope.NewDb();
        Assert.Equal("Primera", (await recovered.Set<ConexionHerramienta>().SingleAsync()).Nombre);
        scope.Db.ChangeTracker.Clear();
        scope.Db.Add(ConexionHerramienta.Crear(otra.Id, Guid.NewGuid(), datos with { Codigo = "intruso" }, now));
        var foreignKey = await Assert.ThrowsAsync<DbUpdateException>(() => scope.Db.SaveChangesAsync());
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, ((PostgresException)foreignKey.InnerException!).SqlState);
        scope.Db.ChangeTracker.Clear();
        Assert.Single(await scope.Db.Set<ConexionHerramienta>().ToArrayAsync());
        var currentCredential = await scope.Db.Set<ProveedorCredencial>().SingleAsync(x => x.Id == credential.Id);
        currentCredential.DarDeBaja(DateTimeOffset.UtcNow);
        await scope.Db.SaveChangesAsync();
        var revoked = await service.GuardarAsync(scope.Office, id, new(2, false, datos with { Nombre = "Primera" }), default);
        Assert.False(revoked.Activo);
        access.Verify(x => x.ExigirAsync(scope.Office, true, It.IsAny<CancellationToken>()), Times.AtLeastOnce);
    }

    [OrchestrationPostgresFact]
    public async Task EspaciosYPermisosDeTodosLosRecursosSeConservanSeparados()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        var now = DateTimeOffset.UtcNow;
        var environment = EntornoEjecucion.Crear(scope.Office, Guid.NewGuid(), new("aislado", "Entorno", "WORKER", "{}", null,
            1000, 1048576, 1048576, 4, 60, "{}", "{}", "{}", "{}", "REANUDABLE", 600), now);
        scope.Db.Add(environment);
        await scope.Db.SaveChangesAsync();
        var shared = RecursoTrabajo.Crear(scope.Office, Guid.NewGuid(), new("equipo", "Archivos", null, "documentos", "workspace:equipo", "{}", null, environment.Id, "COMPARTIDO", null), now);
        var individual = RecursoTrabajo.Crear(scope.Office, Guid.NewGuid(), new("personal", "Personal", null, "documentos", "workspace:personal", "{}", null, environment.Id, "INDIVIDUAL", scope.Member), now);
        scope.Db.AddRange(shared, individual);
        await scope.Db.SaveChangesAsync();
        var integrity = new IntegridadRepository(scope.Db);
        var rules = new ReglasCapacidades(new IntegridadReferencias(integrity), integrity);
        var permissionId = await scope.Db.Set<Nagaira.Office.Features.Permisos.Domain.Entities.Permiso>()
            .Where(x => x.Codigo == "ORQUESTAR").Select(x => x.Id).SingleAsync();
        var permission = await scope.Db.Set<AgentePermiso>().SingleAsync(x => x.AgenteId == scope.Coordinator && x.PermisoId == permissionId);
        var sharedGrant = AgentePermiso.Crear(new(scope.Coordinator, permission.PermisoId, "REQUIERE_APROBACION", scope.Office), now);
        sharedGrant.ConfigurarAlcance(scope.Office, null, null, shared.Id, environment.Id, "{}", null, null, true, sharedGrant.Version);
        await rules.PermisoAsync(sharedGrant, default);
        scope.Db.Add(sharedGrant);
        await scope.Db.SaveChangesAsync();
        var privateGrant = AgentePermiso.Crear(new(scope.Coordinator, permission.PermisoId, "PERMITIDO", scope.Office), now);
        privateGrant.ConfigurarAlcance(scope.Office, null, null, individual.Id, environment.Id, "{}", null, null, true, privateGrant.Version);
        await Assert.ThrowsAsync<DomainValidationException>(() => rules.PermisoAsync(privateGrant, default));
        permission.ConfigurarAlcance(scope.Office, null, null, null, null, "{}", null, null, false, permission.Version);
        await scope.Db.SaveChangesAsync();
        await scope.Repo.Permisos(scope.Office, scope.Coordinator, ["ORQUESTAR"], default);
        Assert.Single(await scope.Db.Set<AgentePermiso>().Where(x => x.AgenteId == scope.Coordinator
            && x.PermisoId == permissionId && x.RecursoId == null && x.Activo).ToArrayAsync());
        Assert.Equal(2, await scope.Db.Set<RecursoTrabajo>().CountAsync());
        Assert.Equal("REQUIERE_APROBACION", (await scope.Db.Set<AgentePermiso>().SingleAsync(x => x.RecursoId == shared.Id)).NivelAutorizacion);
    }
}
