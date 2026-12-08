using Moq;
using Nagaira.Office.Features.EjecucionAislada.Application;
using Nagaira.Office.Features.EjecucionAislada.Domain;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.Shared.Domain;
using Xunit;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class TransporteGitTests
{
    [Theory]
    [InlineData("git_clonar", false, "POST", "/git-receive-pack")]
    [InlineData("git_publicar", false, "POST", "/git-receive-pack")]
    [InlineData("git_clonar", false, "GET", "/../../otra-cuenta")]
    [InlineData("ejecutar", true, "GET", "/info/refs?service=git-upload-pack")]
    public async Task RechazaServicioORutaSinPermiso(string operacion, bool escritura, string metodo, string ruta)
    {
        var transporte = new Mock<ITransporteBinario>(MockBehavior.Strict);
        var plan = Crear(operacion, escritura);
        await Assert.ThrowsAsync<DomainValidationException>(() => new TransporteGit(transporte.Object)
            .EnviarAsync(plan, new(plan.Repositorios[0].Id, metodo, ruta, ""), default));
        transporte.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task NoPermiteCambiarRepositorioNiExcederBytes()
    {
        var transporte = new Mock<ITransporteBinario>(MockBehavior.Strict);
        var plan = Crear("git_clonar", false) with { Configuracion = new("sha256:test", 4, 1) };
        var gateway = new TransporteGit(transporte.Object);
        await Assert.ThrowsAsync<DomainValidationException>(() => gateway.EnviarAsync(plan,
            new(Guid.NewGuid(), "GET", "/info/refs?service=git-upload-pack", ""), default));
        await Assert.ThrowsAsync<DomainValidationException>(() => gateway.EnviarAsync(plan,
            new(plan.Repositorios[0].Id, "POST", "/git-upload-pack", "AAAA"), default));
        transporte.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task PublicacionUsaDestinoFijoYVersionDeCredencialAutorizada()
    {
        var plan = Crear("git_publicar", true);
        var transporte = new Mock<ITransporteBinario>();
        PeticionExterna? enviada = null;
        transporte.Setup(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), It.IsAny<byte[]?>(),
            It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Callback<PeticionExterna, byte[]?, string, string?, CancellationToken>((p, _, _, _, _) => enviada = p)
            .ReturnsAsync(new RespuestaBinaria(200, [1, 2], "application/x-git-receive-pack-result"));
        var respuesta = await new TransporteGit(transporte.Object).EnviarAsync(plan,
            new(plan.Repositorios[0].Id, "POST", "/git-receive-pack", "AQI="), default);
        Assert.NotNull(enviada);
        Assert.Equal(new Uri("https://github.com/organizacion/proyecto.git/git-receive-pack"), enviada.Destino);
        Assert.Equal(plan.Oficina, enviada.OficinaId);
        Assert.Equal(7, enviada.VersionCredencial);
        Assert.Equal("AQI=", respuesta.Cuerpo);
    }

    private static PlanDocker Crear(string operacion, bool escritura)
    {
        var entorno = new EntornoEjecucionDatos("test", "Test", "DOCKER", "{}", null, 1000, 536870912,
            67108864, 32, 60, "{}", "{}", "{}", "{}", "REANUDABLE", 0);
        return new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), entorno, new("sha256:test", 4, 4096),
            new(operacion, 0, "USD"), new([], []), new(Guid.NewGuid()), new(), [], 4096, 4096, 100)
        {
            Repositorios = [new(Guid.NewGuid(), "https://github.com/organizacion/proyecto.git", Guid.NewGuid(), 7, "x-access-token", escritura)]
        };
    }
}
