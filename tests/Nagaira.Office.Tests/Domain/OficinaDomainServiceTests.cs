using Moq;
using Nagaira.Office.Features.Oficinas.Domain.Repositories;
using Nagaira.Office.Features.Oficinas.Domain.Services;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Domain;

public sealed class OficinaDomainServiceTests
{
    [Fact]
    public void CrearUtilizaElRelojInyectado()
    {
        var fecha = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
        var reloj = new Mock<TimeProvider>();
        reloj.Setup(provider => provider.GetUtcNow()).Returns(fecha);
        var service = new OficinaDomainService(Mock.Of<IOficinaRepository>(), reloj.Object);

        var oficina = service.Crear("Oficina", null);

        Assert.Equal(fecha, oficina.FechaCreacion);
    }

    [Fact]
    public async Task ObtenerInexistenteProduceErrorDeDominio()
    {
        var repository = new Mock<IOficinaRepository>();
        var service = new OficinaDomainService(repository.Object, TimeProvider.System);
        using var cancellation = new CancellationTokenSource();
        var id = Guid.NewGuid();

        await Assert.ThrowsAsync<ResourceNotFoundException>(() => service.ObtenerActivaAsync(id, cancellation.Token));

        repository.Verify(value => value.ObtenerActivaAsync(id, cancellation.Token), Times.Once);
    }
}
