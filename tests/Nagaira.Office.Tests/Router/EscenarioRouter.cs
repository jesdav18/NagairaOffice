using Microsoft.Extensions.Options;
using Moq;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Tests.Router;

internal sealed class EscenarioRouter
{
    public Guid Oficina { get; } = Guid.NewGuid();
    public Guid Ejecucion { get; } = Guid.NewGuid();
    public Guid Proveedor { get; } = Guid.NewGuid();
    public Guid Credencial { get; } = Guid.NewGuid();
    public Mock<IRouterRepository> Repository { get; } = new(MockBehavior.Strict);
    public Mock<IProveedorIa> Adapter { get; } = new(MockBehavior.Strict);
    public Mock<IAlmacenSecretos> Secretos { get; } = new(MockBehavior.Strict);
    public List<(Guid Modelo, int Intento)> Inicios { get; } = [];
    public List<(string Estado, string? Error, ConsumoRouter Consumo)> Finales { get; } = [];
    public RouterOptions Opciones { get; } = new()
    {
        MonedaComparacion = "USD",
        TimeoutSegundos = 10,
        AuditoriaTimeoutSegundos = 5,
        EsperaReintentoMilisegundos = 0,
        PrefijoSecretos = "NAGAIRA_TEST_SECRET_",
        MaxRespuestaBytes = 4096,
        MaxPaginasCatalogo = 3
    };

    public SolicitudRouter Solicitud => new(Oficina, Ejecucion, "Hola", 100, ["TEXTO"], [Credencial]);

    public CandidatoModelo Modelo(int prioridad = 1, decimal calidad = 10, decimal precio = 1)
    {
        return new CandidatoModelo(Guid.NewGuid(), Proveedor, "SIMULADO", "https://example.invalid/", "modelo-simulado",
            true, true, prioridad, false, new HashSet<string> { "TEXTO" }, 1000, calidad, precio, precio, "USD", 1000,
            new CredencialRouter(Credencial, Oficina, Proveedor, "env:PRUEBA"));
    }

    public PoliticaRouter Politica(string estrategia = "PRIORIDAD", bool fallback = true, int intentos = 3)
    {
        return new PoliticaRouter(Guid.NewGuid(), estrategia, fallback, intentos);
    }

    public ContextoRouter Contexto(PoliticaRouter politica, params CandidatoModelo[] modelos)
    {
        return new ContextoRouter(Oficina, Ejecucion, null, politica, modelos);
    }

    public RouterAppService Servicio(ContextoRouter contexto)
    {
        Repository.Setup(item => item.CargarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<CancellationToken>())).ReturnsAsync(contexto);
        Repository.Setup(item => item.IniciarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<PoliticaRouter>(),
            It.IsAny<CandidatoModelo>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .Callback<SolicitudRouter, PoliticaRouter, CandidatoModelo, int, CancellationToken>((_, _, modelo, intento, _) => Inicios.Add((modelo.Id, intento)))
            .ReturnsAsync(() => Guid.NewGuid());
        Repository.Setup(item => item.FinalizarAsync(It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<string?>(),
            It.IsAny<ConsumoRouter>(), It.IsAny<CancellationToken>()))
            .Callback<Guid, string, string?, ConsumoRouter, CancellationToken>((_, estado, error, consumo, token) =>
            {
                Assert.False(token.IsCancellationRequested);
                Finales.Add((estado, error, consumo));
            }).Returns(Task.CompletedTask);
        Secretos.Setup(item => item.ResolverAsync(It.IsAny<CredencialRouter>(), Oficina, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Secreto("secreto-simulado"));
        Adapter.SetupGet(item => item.Codigo).Returns("SIMULADO");
        var seleccion = new SeleccionModelo();
        var opciones = Options.Create(Opciones);
        var ejecutor = new EjecutorIntento(Repository.Object, Secretos.Object, [Adapter.Object], seleccion, opciones);
        return new RouterAppService(Repository.Object, seleccion, ejecutor, [Adapter.Object], Secretos.Object, opciones);
    }
}
