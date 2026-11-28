using Moq;
using Nagaira.Office.Features.Oficinas.Application.Dtos;
using Nagaira.Office.Features.Oficinas.Application.Services;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Repositories;
using Nagaira.Office.Features.Oficinas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Infrastructure.Mappers;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Application;

public sealed class OficinaAppServiceTests
{
    private readonly Mock<IOficinaRepository> _repository = new(MockBehavior.Strict);
    private readonly Mock<IOficinaDomainService> _domain = new(MockBehavior.Strict);

    [Fact]
    public async Task CrearValidaAntesDeAgregarYGuardar()
    {
        using var cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        var oficina = Oficina.Crear("Oficina", null, DateTimeOffset.UtcNow);
        var sequence = new MockSequence();
        _domain.InSequence(sequence).Setup(service => service.Crear("Oficina", null)).Returns(oficina);
        _domain.InSequence(sequence).Setup(service => service.AsignarReferenciasAsync(oficina, null, null, token)).Returns(Task.CompletedTask);
        _repository.InSequence(sequence).Setup(repository => repository.AgregarAsync(oficina, token)).Returns(Task.CompletedTask);
        _repository.InSequence(sequence).Setup(repository => repository.GuardarCambiosAsync(token)).Returns(Task.CompletedTask);

        var result = await CreateService().CrearAsync(new GuardarOficinaDto("Oficina", null), token);

        Assert.Equal(oficina.Id, result.Id);
        _domain.VerifyAll();
        _repository.VerifyAll();
    }

    [Fact]
    public async Task CrearInvalidaNoAccedeAPersistencia()
    {
        _domain.Setup(service => service.Crear(" ", null)).Throws(new DomainValidationException("Inválida"));

        await Assert.ThrowsAsync<DomainValidationException>(() =>
            CreateService().CrearAsync(new GuardarOficinaDto(" ", null), CancellationToken.None));

        _repository.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ActualizarCoordinaDominioYGuardado()
    {
        var oficina = Oficina.Crear("Inicial", null, DateTimeOffset.UtcNow);
        var sequence = new MockSequence();
        _domain.InSequence(sequence)
            .Setup(service => service.ObtenerActivaAsync(oficina.Id, CancellationToken.None))
            .ReturnsAsync(oficina);
        _domain.InSequence(sequence).Setup(service => service.Actualizar(oficina, "Nueva", null));
        _domain.InSequence(sequence).Setup(service => service.AsignarReferenciasAsync(oficina, null, null, CancellationToken.None)).Returns(Task.CompletedTask);
        _repository.InSequence(sequence)
            .Setup(repository => repository.GuardarCambiosAsync(CancellationToken.None))
            .Returns(Task.CompletedTask);

        await CreateService().ActualizarAsync(oficina.Id, new GuardarOficinaDto("Nueva", null), CancellationToken.None);

        _domain.VerifyAll();
        _repository.VerifyAll();
    }

    [Fact]
    public async Task DesactivarCoordinaDominioYGuardado()
    {
        var oficina = Oficina.Crear("Oficina", null, DateTimeOffset.UtcNow);
        var sequence = new MockSequence();
        _domain.InSequence(sequence)
            .Setup(service => service.ObtenerActivaAsync(oficina.Id, CancellationToken.None))
            .ReturnsAsync(oficina);
        _domain.InSequence(sequence).Setup(service => service.Desactivar(oficina));
        _repository.InSequence(sequence)
            .Setup(repository => repository.GuardarCambiosAsync(CancellationToken.None))
            .Returns(Task.CompletedTask);

        await CreateService().DesactivarAsync(oficina.Id, CancellationToken.None);

        _domain.VerifyAll();
        _repository.VerifyAll();
    }

    [Fact]
    public async Task ErrorDePersistenciaSePropaga()
    {
        var oficina = Oficina.Crear("Oficina", null, DateTimeOffset.UtcNow);
        _domain.Setup(service => service.Crear("Oficina", null)).Returns(oficina);
        _domain.Setup(service => service.AsignarReferenciasAsync(oficina, null, null, CancellationToken.None)).Returns(Task.CompletedTask);
        _repository.Setup(repository => repository.AgregarAsync(oficina, CancellationToken.None)).Returns(Task.CompletedTask);
        _repository.Setup(repository => repository.GuardarCambiosAsync(CancellationToken.None))
            .ThrowsAsync(new InvalidOperationException("Persistencia fallida"));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            CreateService().CrearAsync(new GuardarOficinaDto("Oficina", null), CancellationToken.None));
    }

    [Fact]
    public async Task ListarMapeaLosResultadosDelRepositorio()
    {
        var oficina = Oficina.Crear("Oficina", null, DateTimeOffset.UtcNow);
        _repository.Setup(repository => repository.ListarActivasAsync(CancellationToken.None))
            .ReturnsAsync(new[] { oficina });

        var result = await CreateService().ListarAsync(CancellationToken.None);

        Assert.Equal(oficina.Id, Assert.Single(result).Id);
        _domain.VerifyNoOtherCalls();
    }

    private OficinaAppService CreateService()
    {
        return new OficinaAppService(_domain.Object, _repository.Object, new OficinaMapper());
    }
}
