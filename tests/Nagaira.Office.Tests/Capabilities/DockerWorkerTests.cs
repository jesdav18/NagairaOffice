using System.Text.Json;
using Moq;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.EjecucionAislada.Application;
using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.EjecucionAislada.Infrastructure;
using Nagaira.Office.Features.EntornosEjecucion.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class DockerFactAttribute : FactAttribute
{
    public DockerFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NAGAIRA_DOCKER_IMAGE")))
            Skip = "Requiere imagen worker Docker real configurada.";
    }
}

public sealed class DockerWorkerTests
{
    [DockerFact]
    public async Task ArchivosPersistenEntreContenedoresConEspaciosGenericos()
    {
        var f = Crear();
        var plan = Plan(f, "escribir", new(f.Recurso, "documentos/informe.txt", "informe verificado"));
        await Ejecutar(f, plan);
        var result = await Ejecutar(f, plan with { Operacion = new("leer", 0, "USD"), Parametros = new(f.Recurso, "documentos/informe.txt") });
        Assert.Contains("informe verificado", result);
        var aislado = await Ejecutar(f, plan with { Oficina = Guid.NewGuid(), Operacion = new("leer", 0, "USD"), Parametros = new(f.Recurso, "documentos/informe.txt") });
        Assert.Contains("false", aislado);
    }

    [DockerFact]
    public async Task CompilaEjecutaYHaceCommitEnElMismoMotor()
    {
        var f = Crear();
        var script = "dotnet new console --no-restore && dotnet build --ignore-failed-sources && dotnet run --no-build && git init && git -c user.name=Prueba -c user.email=prueba@example.test add Program.cs && git -c user.name=Prueba -c user.email=prueba@example.test commit -m prueba && git log -1 --format=%s";
        var plan = Plan(f, "ejecutar", new(f.Recurso, Argumentos: ["/bin/sh", "-c", script]));
        var result = await Ejecutar(f, plan);
        using var json = JsonDocument.Parse(result);
        Assert.True(json.RootElement.GetProperty("correcto").GetBoolean());
        var datos = json.RootElement.GetProperty("datos");
        Assert.True(datos.GetProperty("codigoSalida").GetInt32() == 0, result);
        Assert.Contains("Hello, World!", datos.GetProperty("salida").GetString());
        Assert.Contains("prueba", datos.GetProperty("salida").GetString());
        var replay = await Ejecutar(f, plan with { Parametros = new(f.Recurso, Argumentos: ["git", "log", "-1", "--format=%s"]) });
        Assert.Contains("prueba", replay);
    }

    [DockerFact]
    public async Task SoloLecturaNoPermiteChmodNiEscrituraYNoHayRedNiPrivilegios()
    {
        var f = Crear();
        var seed = Plan(f, "escribir", new(f.Recurso, "protegido.txt", "original"));
        await Ejecutar(f, seed);
        var otro = Guid.NewGuid();
        var script = $"test $(id -u) = 65534 && test ! -w /etc && test $(cat /sys/fs/cgroup/pids.max) = 32 && test $(cat /sys/fs/cgroup/memory.max) = 536870912 && test $(ls /sys/class/net | wc -l) = 1 && ! chmod 777 /workspace/{f.Recurso}/protegido.txt && ! echo alterado > /workspace/{f.Recurso}/protegido.txt";
        var plan = seed with
        {
            Operacion = new("ejecutar", 0, "USD"),
            Parametros = new(otro, Argumentos: ["/bin/sh", "-c", script]),
            Espacios = [new(f.Recurso, false, "REANUDABLE"), new(otro, true, "REANUDABLE")]
        };
        var result = await Ejecutar(f, plan);
        using var doc = JsonDocument.Parse(result);
        Assert.Equal(0, doc.RootElement.GetProperty("datos").GetProperty("codigoSalida").GetInt32());
        var original = await Ejecutar(f, seed with { Operacion = new("leer", 0, "USD"), Parametros = new(f.Recurso, "protegido.txt") });
        Assert.Contains("original", original);
    }

    [DockerFact]
    public async Task RechazaTraversalYSymlinksSinPublicarSnapshot()
    {
        var f = Crear();
        var plan = Plan(f, "leer", new(f.Recurso, "../../etc/passwd"));
        var result = await Ejecutar(f, plan);
        Assert.Contains("false", result);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Ejecutar(f, plan with
        {
            Operacion = new("ejecutar", 0, "USD"), Parametros = new(f.Recurso, Argumentos: ["/bin/sh", "-c", "ln -s /etc/passwd enlace"])
        }));
        var listado = await Ejecutar(f, plan with { Operacion = new("listar", 0, "USD"), Parametros = new(f.Recurso) });
        Assert.DoesNotContain("enlace", listado);
    }

    [DockerFact]
    public async Task CancelaProcesoSinGuardarCambiosParciales()
    {
        var f = Crear();
        var plan = Plan(f, "ejecutar", new(f.Recurso, Argumentos: ["/bin/sh", "-c", "echo parcial > parcial.txt; sleep 120"]));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Ejecutar(f, plan, timeout.Token));
        var result = await Ejecutar(f, plan with { Operacion = new("listar", 0, "USD"), Parametros = new(f.Recurso) });
        Assert.DoesNotContain("parcial.txt", result);
    }

    [DockerFact]
    public async Task ClonaRepositorioPublicoMedianteTransporteSeguroSinRedEnWorker()
    {
        var f = Crear();
        var remoto = Guid.NewGuid();
        var plan = Plan(f, "git_clonar", new(f.Recurso, Directorio: "repo", RepositorioId: remoto)) with
        {
            Configuracion = new(f.Options.Value.ImagenesAutorizadas[0], 8, 8388608),
            Repositorios = [new(remoto, "https://github.com/octocat/Hello-World.git", null, null, null, false)]
        };
        var credenciales = new Moq.Mock<Nagaira.Office.Features.IntegracionesHerramientas.Application.ICredencialExterna>();
        credenciales.Setup(x => x.ResolverAsync(Moq.It.IsAny<Nagaira.Office.Features.IntegracionesHerramientas.Application.PeticionExterna>(), Moq.It.IsAny<CancellationToken>()))
            .ReturnsAsync((string?)null);
        var transporte = new TransporteGit(new Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure.TransporteExterno(credenciales.Object));
        await using (var turno = await f.Almacen.BloquearAsync(plan, default))
        {
            var result = await new ProcesoDocker(f.Options, transporte).EjecutarAsync(plan, Guid.NewGuid().ToString(),
                await f.Almacen.LeerAsync(plan, default), default);
            using var json = JsonDocument.Parse(result.Resultado);
            Assert.True(json.RootElement.GetProperty("datos").GetProperty("codigoSalida").GetInt32() == 0, result.Resultado);
            await f.Almacen.GuardarAsync(plan, result.Snapshots, default);
        }
        var lectura = await Ejecutar(f, plan with { Operacion = new("leer", 0, "USD"), Parametros = new(f.Recurso, "repo/README") });
        Assert.Contains("Hello World", lectura);
    }

    [Fact]
    public async Task BloqueoCompartidoSerializaMismoRecursoSinBloquearOtro()
    {
        var f = Crear();
        var plan = Plan(f, "listar", new(f.Recurso));
        await using var primero = await f.Almacen.BloquearAsync(plan, default);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
            await f.Almacen.BloquearAsync(plan, timeout.Token));
        var otro = plan with { Espacios = [new(Guid.NewGuid(), true, "REANUDABLE")] };
        await using var paralelo = await f.Almacen.BloquearAsync(otro, default);
    }

    internal sealed record Fixture(IOptions<DockerWorkerOptions> Options, AlmacenEspacios Almacen, Guid Recurso, Guid Oficina, Guid Entorno);

    internal static Fixture Crear()
    {
        var root = Path.Combine(Path.GetTempPath(), "nagaira-worker-tests", Guid.NewGuid().ToString("N"));
        var settings = Options.Create(new DockerWorkerOptions
        {
            Ejecutable = Environment.GetEnvironmentVariable("NAGAIRA_DOCKER_EXE") ?? "docker",
            Contexto = "desktop-linux", DirectorioSnapshots = root,
            ImagenesAutorizadas = [Environment.GetEnvironmentVariable("NAGAIRA_DOCKER_IMAGE") ?? "sha256:test"],
            MaxSnapshotBytes = 16 * 1024 * 1024, MaxArchivos = 10000,
            MaxAlmacenamientoBytes = 128 * 1024 * 1024, TiempoLimpiezaSegundos = 15
        });
        return new(settings, new(settings, TimeProvider.System), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
    }

    private static PlanDocker Plan(Fixture f, string operacion, ParametrosDocker parametros)
    {
        var entorno = new EntornoEjecucionDatos("prueba", "Prueba", "DOCKER", "{}", null, 1000, 536870912,
            67108864, 32, 180, "{\"modo\":\"SIN_RED\"}", "{\"raiz\":\"/workspace\"}", "{}", "{}", "REANUDABLE", 0);
        return new(f.Oficina, Guid.NewGuid(), f.Entorno, entorno, new(f.Options.Value.ImagenesAutorizadas[0]),
            new(operacion, 0, "USD"), new(["leer", "listar", "escribir", "ejecutar"], ["/bin/sh", "git", "dotnet"]), parametros,
            new() { ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1", ["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1" },
            [new(f.Recurso, true, "REANUDABLE")], 32768, f.Options.Value.MaxSnapshotBytes, f.Options.Value.MaxArchivos);
    }

    private static async Task<string> Ejecutar(Fixture f, PlanDocker plan, CancellationToken ct = default)
    {
        await using var turno = await f.Almacen.BloquearAsync(plan, ct);
        var input = await f.Almacen.LeerAsync(plan, ct);
        var result = await new ProcesoDocker(f.Options).EjecutarAsync(plan, Guid.NewGuid().ToString(), input, ct);
        await f.Almacen.GuardarAsync(plan, result.Snapshots, ct);
        return result.Resultado;
    }
}
