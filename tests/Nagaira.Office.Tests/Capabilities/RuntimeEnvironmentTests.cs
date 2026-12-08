using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Moq;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Tests.Router;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class RuntimeEnvironmentTests
{
    [OrchestrationPostgresFact]
    public async Task DescubreEntornoPermitidoSinAsignarloPreviamenteALaEjecucion()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO", true);
        var entorno = await PrepararEntorno(f, pedido);
        var otro = CrearEntorno(f.Office, "otro");
        f.Db.Add(otro);
        await f.Db.SaveChangesAsync();
        var token = Guid.NewGuid();
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "TokenArrendamiento"={token},"ArrendamientoHasta"={DateTimeOffset.UtcNow.AddMinutes(5)} WHERE "Id"={pedido.EjecucionId}""");
        var paso = await f.Repo.CargarPasoAsync(pedido.EjecucionId, token, ["NATIVO_ARTEFACTOS"], default);
        Assert.NotNull(paso?.Solicitud);
        Assert.Contains(entorno.Id.ToString(), paso.Solicitud.Texto);
        Assert.DoesNotContain(otro.Id.ToString(), paso.Solicitud.Texto);
        Assert.DoesNotContain("LimiteMemoriaBytes", paso.Solicitud.Texto);
        entorno = await f.Db.Set<EntornoEjecucion>().SingleAsync(x => x.Id == entorno.Id);
        entorno.Actualizar(entorno.DatosActuales(), entorno.Revision, false, DateTimeOffset.UtcNow);
        await f.Db.SaveChangesAsync();
        await f.Repo.ObservarAsync(paso, "ERROR_RUNTIME", "Actualizar capacidades", null, default);
        var actualizado = await f.Repo.CargarPasoAsync(pedido.EjecucionId, token, ["NATIVO_ARTEFACTOS"], default);
        Assert.DoesNotContain(entorno.Id.ToString(), actualizado!.Solicitud!.Texto);
    }

    [OrchestrationPostgresFact]
    public async Task ContextoConservaLimitesYPoliticasDelEntornoAutorizado()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO", true);
        var entorno = await PrepararEntorno(f, pedido);
        var adaptador = Adaptador();
        var repositorio = new InvocacionHerramientaRepository(f.Db, TimeProvider.System);
        var turno = await repositorio.PrepararAsync(f.Office, pedido with { EntornoId = entorno.Id },
            new Dictionary<string, IAdaptadorHerramienta> { [adaptador.Codigo] = adaptador }, default);
        Assert.NotNull(turno.Contexto);
        using var contexto = JsonDocument.Parse(turno.Contexto.Configuracion);
        var datos = contexto.RootElement.GetProperty("entorno").GetProperty("datos");
        Assert.Equal(entorno.LimiteDiscoBytes, datos.GetProperty("LimiteDiscoBytes").GetInt64());
        Assert.Equal(entorno.PoliticaRed, datos.GetProperty("PoliticaRed").GetString());
        var artefacto = await f.Db.Set<Artefacto>().SingleAsync(x => x.Id == turno.Invocacion.ConfiguracionEfectivaArtefactoId);
        Assert.Contains("LimiteDiscoBytes", artefacto.Ubicacion);
    }

    [OrchestrationPostgresFact]
    public async Task EjecucionFijadaNoPuedeCambiarNiOmitirSuEntorno()
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var pedido = await ToolEngineTests.Preparar(f, "PERMITIDO", true);
        var entorno = await PrepararEntorno(f, pedido);
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "EntornoEjecucionId"={entorno.Id} WHERE "Id"={pedido.EjecucionId}""");
        f.Db.ChangeTracker.Clear();
        var adaptador = Adaptador();
        var repositorio = new InvocacionHerramientaRepository(f.Db, TimeProvider.System);
        var adaptadores = new Dictionary<string, IAdaptadorHerramienta> { [adaptador.Codigo] = adaptador };
        await Assert.ThrowsAsync<DomainValidationException>(() => repositorio.PrepararAsync(f.Office, pedido, adaptadores, default));
        await Assert.ThrowsAsync<DomainValidationException>(() => repositorio.PrepararAsync(f.Office,
            pedido with { EntornoId = Guid.NewGuid() }, adaptadores, default));
    }

    private static IAdaptadorHerramienta Adaptador()
    {
        var adaptador = new Mock<IAdaptadorHerramienta>();
        adaptador.SetupGet(x => x.Codigo).Returns("NATIVO_ARTEFACTOS");
        adaptador.Setup(x => x.Validar(It.IsAny<ContextoHerramienta>(), "USD")).Returns(new CotizacionHerramienta(0, "USD"));
        return adaptador.Object;
    }

    private static async Task<EntornoEjecucion> PrepararEntorno(OrquestacionPostgresTests.Scope f, SolicitarHerramienta pedido)
    {
        var entorno = CrearEntorno(f.Office, "aislado");
        f.Db.Add(entorno);
        var accion = await f.Db.Set<AccionHerramienta>().SingleAsync(x => x.Id == pedido.AccionId);
        var recurso = await f.Db.Set<RecursoTrabajo>().SingleAsync(x => x.Id == pedido.Recursos[0].RecursoId);
        recurso.Actualizar(recurso.DatosActuales() with { EntornoEjecucionId = entorno.Id }, recurso.Revision, true, DateTimeOffset.UtcNow);
        var permiso = await f.Db.Set<AgentePermiso>().SingleAsync(x => x.RecursoId == recurso.Id);
        permiso.ConfigurarAlcance(f.Office, accion.HerramientaId, accion.Id, recurso.Id, entorno.Id,
            "{}", null, null, true, permiso.Version);
        await f.Db.SaveChangesAsync();
        return entorno;
    }

    private static EntornoEjecucion CrearEntorno(Guid oficina, string codigo)
        => EntornoEjecucion.Crear(oficina, Guid.NewGuid(), new(codigo, codigo, "DOCKER", "{}", null,
            1000, 268435456, 104857600, 32, 60, "{}", "{}", "{}", "{}", "REANUDABLE", 3600), DateTimeOffset.UtcNow);
}
