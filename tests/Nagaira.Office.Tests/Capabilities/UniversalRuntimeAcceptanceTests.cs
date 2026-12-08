using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.AgentRuntime.Application;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Orquestacion.Infrastructure;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;
using Nagaira.Office.Tests.Router;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class UniversalRuntimeAcceptanceTests
{
    [DockerPostgresFact]
    public Task DesarrolloCorrigeErrorRealYConservaCommit() => Validar("desarrollo", [
        "printf 'assert 2 + 2 == 5\\n' > verificar.py; python3 verificar.py",
        "printf 'assert 2 + 2 == 4\\nprint(\"PRUEBA_CORRECTA\")\\n' > verificar.py; python3 -m py_compile verificar.py && python3 verificar.py && git init && git add verificar.py && git -c user.name=Prueba -c user.email=prueba@example.test commit -m validado",
        "python3 verificar.py && git log -1 --format=%s"
    ], "PRUEBA_CORRECTA", true);

    [DockerPostgresFact]
    public Task MarketingAnalizaCatalogoYPreparaCampanaSinPublicar() => Validar("marketing", [
        "printf '[{\"producto\":\"Agenda\",\"precio\":12,\"stock\":8}]' > catalogo.json",
        "python3 -c 'import json; p=json.load(open(\"catalogo.json\"))[0]; assert p[\"stock\"]>0; json.dump({\"titulo\":\"Organiza tu semana\",\"producto\":p[\"producto\"],\"estado\":\"BORRADOR\"},open(\"campana.json\",\"w\"))'",
        "python3 -c 'import json; c=json.load(open(\"campana.json\")); assert c[\"estado\"]==\"BORRADOR\"; print(\"CAMPANA_VERIFICADA\",c[\"producto\"])'"
    ], "CAMPANA_VERIFICADA", false);

    [DockerPostgresFact]
    public Task AdministracionProcesaDocumentosYGeneraReporte() => Validar("administracion", [
        "printf 'concepto,importe\\nLicencias,12\\nServicios,8\\n' > movimientos.csv",
        "python3 -c 'import csv,json; total=sum(int(r[\"importe\"]) for r in csv.DictReader(open(\"movimientos.csv\"))); json.dump({\"total\":total},open(\"reporte.json\",\"w\"))'",
        "python3 -c 'import json; r=json.load(open(\"reporte.json\")); assert r[\"total\"]==20; print(\"REPORTE_VERIFICADO\",r[\"total\"])'"
    ], "REPORTE_VERIFICADO", false);

    private static async Task Validar(string caso, string[] comandos, string evidencia, bool esperaError)
    {
        await using var f = await OrquestacionPostgresTests.Scope.Create();
        var settings = DockerWorkerTests.Crear().Options;
        var pedido = await DockerPostgresTests.Preparar(f, settings, "PERMITIDO");
        var entorno = await f.Db.Set<EntornoEjecucion>().SingleAsync();
        var ahora = DateTimeOffset.UtcNow;
        entorno.Actualizar(entorno.DatosActuales() with
        {
            PoliticaOperaciones = "{\"acciones\":[\"ejecutar\"],\"comandos\":[\"/bin/sh\"]}",
            TiempoMaximoSegundos = 90
        }, entorno.Revision, true, ahora);
        var anterior = await f.Db.Set<AccionHerramienta>().SingleAsync(x => x.Id == pedido.AccionId);
        var accion = AccionHerramienta.Crear(f.Office, Guid.NewGuid(), anterior.DatosActuales() with
        {
            Version = 3, Codigo = "procesar", Nombre = "Procesar recurso", ClaseEfecto = "EJECUCION",
            TimeoutSegundos = 90,
            ConfiguracionOperacion = "{\"operacion\":\"ejecutar\",\"costoMaximo\":0,\"moneda\":\"USD\"}"
        }, ahora);
        f.Db.Add(accion);
        var permiso = await f.Db.Set<AgentePermiso>().SingleAsync(x => x.RecursoId == pedido.Recursos[0].RecursoId);
        permiso.ConfigurarAlcance(f.Office, accion.HerramientaId, accion.Id, permiso.RecursoId, entorno.Id,
            "{}", null, null, true, permiso.Version);
        await f.Db.SaveChangesAsync();
        await f.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='PENDIENTE' WHERE "Id"={pedido.EjecucionId}""");
        var llamadas = 0;
        f.Router.Setup(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((SolicitudRouter solicitud, CancellationToken _) =>
            {
                var n = Interlocked.Increment(ref llamadas);
                if (n == 2 && esperaError) Assert.Contains("AssertionError", solicitud.Texto);
                if (n == comandos.Length + 1) Assert.Contains(evidencia, solicitud.Texto);
                var respuesta = n <= comandos.Length ? JsonSerializer.Serialize(new
                {
                    accion = "herramienta", accionId = accion.Id, entornoId = entorno.Id,
                    parametros = new { recursoId = pedido.Recursos[0].RecursoId, argumentos = new[] { "/bin/sh", "-c", comandos[n - 1] } },
                    recursos = pedido.Recursos
                }, JsonDocker.Opciones) : JsonSerializer.Serialize(new { accion = "entregar", texto = caso + ": " + evidencia });
                return new Nagaira.Office.Features.Router.Application.ResultadoRouter(true, null, null, respuesta, null, 1);
            });
        var motor = DockerPostgresTests.Motor(f.Db, settings);
        var repo = new OrquestacionRepository(f.Db,
            new IntegridadGrafoTareas(new Nagaira.Office.Features.Shared.Infrastructure.IntegridadRepository(f.Db)),
            Options.Create(new CatalogoOptions()), TimeProvider.System, new RuntimeAgentes(f.Router.Object, motor));
        Assert.True(await repo.Procesar(default));
        f.Db.ChangeTracker.Clear();
        var invocaciones = await f.Db.Set<InvocacionHerramienta>().OrderBy(x => x.Secuencia).ToArrayAsync();
        Assert.Equal(comandos.Length, invocaciones.Length);
        Assert.All(invocaciones, x => Assert.Equal("COMPLETADA", x.Estado));
        var resultados = await f.Db.Set<Artefacto>().Where(x => invocaciones.Select(i => i.ResultadoArtefactoId).Contains(x.Id)).ToArrayAsync();
        Assert.Contains(resultados, x => x.Ubicacion.Contains(evidencia));
        Assert.Equal("EN_REVISION", (await f.Db.Set<Solicitud>().SingleAsync()).Estado);
        Assert.Equal(comandos.Length + 1, llamadas);
        var aprobacion = await f.Db.Set<Aprobacion>().SingleAsync(x => x.Accion == "ACEPTAR_SOLICITUD");
        await repo.Aprobar(f.Office, f.User, aprobacion.Id, new(true, "Evidencia verificada: " + evidencia), default);
        Assert.Equal("ACEPTADA", (await f.Db.Set<Solicitud>().AsNoTracking().SingleAsync()).Estado);
        Assert.False(await repo.Procesar(default));
        Assert.Equal(comandos.Length, await f.Db.Set<InvocacionHerramienta>().CountAsync());
    }
}
