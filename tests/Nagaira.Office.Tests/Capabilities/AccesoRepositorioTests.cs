using System.Net;
using System.Text;
using Moq;
using Nagaira.Office.Features.CapacidadesConfiguracion.Application;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class AccesoRepositorioTests
{
    [Fact]
    public async Task SinAccesoALaOficinaNoConsultaGitHub()
    {
        var access = new Mock<IAccesoCatalogo>();
        access.Setup(x => x.ExigirAsync(It.IsAny<Guid>(), true, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DomainValidationException("Sin acceso"));
        var transport = new Mock<ITransporteBinario>(MockBehavior.Strict);
        await Assert.ThrowsAsync<DomainValidationException>(() => new AccesoRepositorioAppService(access.Object, transport.Object)
            .ProbarAsync(Guid.NewGuid(), new("https://github.com/owner/repo", Guid.NewGuid(), "user"), default));
        transport.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task VerificaSoloLecturaConLaCredencialDeLaOficina()
    {
        var office = Guid.NewGuid();
        var credential = Guid.NewGuid();
        var access = new Mock<IAccesoCatalogo>();
        var transport = new Mock<ITransporteBinario>(MockBehavior.Strict);
        transport.Setup(x => x.EnviarAsync(It.Is<PeticionExterna>(p => p.OficinaId == office && p.CredencialId == credential
            && p.Metodo == "GET" && p.Destino.AbsoluteUri == "https://github.com/owner/repo.git/info/refs?service=git-upload-pack"),
            null, It.IsAny<string>(), "x-access-token", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RespuestaBinaria(200, Encoding.UTF8.GetBytes("001e# service=git-upload-pack\n0000"), "application/x-git-upload-pack-advertisement"));
        var result = await new AccesoRepositorioAppService(access.Object, transport.Object)
            .ProbarAsync(office, new("https://github.com/owner/repo", credential, "x-access-token"), default);
        Assert.True(result.Exito);
        access.Verify(x => x.ExigirAsync(office, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task RechazoExplicaEstadoSinExponerDatosExternos(HttpStatusCode status)
    {
        var transport = new Mock<ITransporteBinario>();
        transport.Setup(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), null, It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("secreto-no-exponer", null, status));
        var result = await new AccesoRepositorioAppService(Mock.Of<IAccesoCatalogo>(), transport.Object)
            .ProbarAsync(Guid.NewGuid(), new("https://github.com/owner/repo.git", Guid.NewGuid(), "usuario"), default);
        Assert.False(result.Exito);
        Assert.Equal((int)status, result.EstadoHttp);
        Assert.Contains(((int)status).ToString(), result.Mensaje);
        Assert.DoesNotContain("secreto-no-exponer", result.Mensaje);
    }

    [Theory]
    [InlineData("https://github.com.evil.test/owner/repo")]
    [InlineData("https://github.com:8443/owner/repo")]
    [InlineData("https://user:password@github.com/owner/repo")]
    [InlineData("https://github.com/owner/repo?secret=123")]
    [InlineData("http://localhost/owner/repo")]
    public async Task RechazaDestinosSinEnviarCredenciales(string url)
    {
        var transport = new Mock<ITransporteBinario>(MockBehavior.Strict);
        await Assert.ThrowsAsync<DomainValidationException>(() => new AccesoRepositorioAppService(Mock.Of<IAccesoCatalogo>(), transport.Object)
            .ProbarAsync(Guid.NewGuid(), new(url, Guid.NewGuid(), "user"), default));
        transport.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RespuestaHtmlNoConfirmaAccesoGit()
    {
        var transport = new Mock<ITransporteBinario>();
        transport.Setup(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), null, It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RespuestaBinaria(200, Encoding.UTF8.GetBytes("<html>Login</html>"), "text/html"));
        var result = await new AccesoRepositorioAppService(Mock.Of<IAccesoCatalogo>(), transport.Object)
            .ProbarAsync(Guid.NewGuid(), new("https://github.com/owner/repo", null, null), default);
        Assert.False(result.Exito);
    }
}
