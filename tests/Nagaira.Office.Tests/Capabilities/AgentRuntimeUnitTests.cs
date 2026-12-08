using Nagaira.Office.Features.Shared.Domain;
using Moq;
using Nagaira.Office.Features.AgentRuntime.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class AgentRuntimeUnitTests
{
    [Fact]
    public async Task CorreccionesSeDetienenEnElLimiteConfigurado()
    {
        var router = new Mock<IRouterAppService>();
        router.Setup(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResultadoRouter(true, null, null, "formato invalido", null, 1));
        var repository = new Mock<IRuntimeRepository>();
        var ejecucion = Guid.NewGuid();
        var token = Guid.NewGuid();
        var solicitud = new SolicitudRouter(Guid.NewGuid(), ejecucion, "objetivo", 100, ["TEXTO"], []);
        var correcciones = 0;
        string? respuesta = null;
        repository.Setup(x => x.CargarPasoAsync(ejecucion, token, It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => new PasoRuntime(solicitud.OficinaId, ejecucion, token, correcciones + 1,
                2, correcciones, solicitud, respuesta, 60));
        repository.Setup(x => x.GuardarRespuestaAsync(It.IsAny<PasoRuntime>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
            .Callback<PasoRuntime, string, CancellationToken>((p, text, ct) => respuesta = text).Returns(Task.CompletedTask);
        repository.Setup(x => x.ObservarAsync(It.IsAny<PasoRuntime>(), "ERROR_RUNTIME", It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
            .Callback(() => { correcciones++; respuesta = null; }).Returns(Task.CompletedTask);
        repository.Setup(x => x.BloquearAsync(It.IsAny<PasoRuntime>(), It.IsAny<string>(), false, It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        var runtime = new RuntimeAgentes(router.Object, new MotorHerramientas(Mock.Of<IInvocacionHerramientaRepository>(), []));
        await runtime.EjecutarAsync(repository.Object, ejecucion, token, default);
        Assert.Equal(2, correcciones);
        router.Verify(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()), Times.Exactly(3));
        repository.Verify(x => x.BloquearAsync(It.IsAny<PasoRuntime>(), It.IsAny<string>(), false, It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(x => x.FinalizarAsync(It.IsAny<PasoRuntime>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RespuestaNoConfirmadaBloqueaSinReenvio()
    {
        var router = new Mock<IRouterAppService>();
        router.Setup(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ResultadoRouter(false, null, null, null, "sin confirmar", 1));
        var repository = new Mock<IRuntimeRepository>();
        var ejecucion = Guid.NewGuid();
        var token = Guid.NewGuid();
        var solicitud = new SolicitudRouter(Guid.NewGuid(), ejecucion, "objetivo", 100, ["TEXTO"], []);
        repository.Setup(x => x.CargarPasoAsync(ejecucion, token, It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new PasoRuntime(solicitud.OficinaId, ejecucion, token, 1, 2, 0, solicitud, null, 60));
        var runtime = new RuntimeAgentes(router.Object, new MotorHerramientas(Mock.Of<IInvocacionHerramientaRepository>(), []));
        await runtime.EjecutarAsync(repository.Object, ejecucion, token, default);
        router.Verify(x => x.EjecutarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(x => x.BloquearAsync(It.IsAny<PasoRuntime>(), It.IsAny<string>(), true, It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(x => x.GuardarRespuestaAsync(It.IsAny<PasoRuntime>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }
    [Fact]
    public async Task RecursoOcupadoBloqueaSinPedirCorreccionesAlModelo()
    {
        var router = new Mock<IRouterAppService>(MockBehavior.Strict);
        var repository = new Mock<IRuntimeRepository>();
        var tools = new Mock<IInvocacionHerramientaRepository>();
        var ejecucion = Guid.NewGuid();
        var token = Guid.NewGuid();
        var oficina = Guid.NewGuid();
        var respuesta = System.Text.Json.JsonSerializer.Serialize(new
        {
            accion = "herramienta", accionId = Guid.NewGuid(),
            parametros = new { }, recursos = Array.Empty<object>()
        });
        var paso = new PasoRuntime(oficina, ejecucion, token, 1, 2, 0, null, respuesta, 60);
        repository.Setup(x => x.CargarPasoAsync(ejecucion, token,
            It.IsAny<IReadOnlyCollection<string>>(), It.IsAny<CancellationToken>())).ReturnsAsync(paso);
        const string motivo = "El recurso esta ocupado por una invocacion INCIERTA.";
        tools.Setup(x => x.PrepararAsync(oficina, It.IsAny<SolicitarHerramienta>(),
            It.IsAny<IReadOnlyDictionary<string, IAdaptadorHerramienta>>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DomainConflictException(motivo));

        var runtime = new RuntimeAgentes(router.Object, new MotorHerramientas(tools.Object, []));
        await runtime.EjecutarAsync(repository.Object, ejecucion, token, default);

        repository.Verify(x => x.BloquearAsync(paso, motivo, false, It.IsAny<CancellationToken>()), Times.Once);
        repository.Verify(x => x.ObservarAsync(It.IsAny<PasoRuntime>(), It.IsAny<string>(),
            It.IsAny<string>(), It.IsAny<Guid?>(), It.IsAny<CancellationToken>()), Times.Never);
        tools.Verify(x => x.PrepararAsync(oficina, It.IsAny<SolicitarHerramienta>(),
            It.IsAny<IReadOnlyDictionary<string, IAdaptadorHerramienta>>(), It.IsAny<CancellationToken>()), Times.Once);
        router.VerifyNoOtherCalls();
    }}
