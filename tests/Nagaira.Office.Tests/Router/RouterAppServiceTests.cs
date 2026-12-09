using Moq;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Tests.Router;

public sealed class RouterAppServiceTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReintentaYRespetaFallback(bool fallback)
    {
        var escenario = new EscenarioRouter();
        var primero = escenario.Modelo(1);
        var segundo = escenario.Modelo(2);
        var servicio = escenario.Servicio(escenario.Contexto(escenario.Politica(fallback: fallback), primero, segundo));
        escenario.Adapter.SetupSequence(item => item.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(),
            It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FalloProveedor("LIMITE_PROVEEDOR", true))
            .ReturnsAsync(new RespuestaProveedor("respuesta", 10, 20));
        var resultado = await servicio.EjecutarAsync(escenario.Solicitud, CancellationToken.None);
        Assert.True(resultado.Exito);
        Assert.Equal(2, resultado.Intentos);
        Assert.Equal(fallback ? segundo.Id : primero.Id, escenario.Inicios[1].Modelo);
        Assert.Equal("FALLIDA", escenario.Finales[0].Estado);
        Assert.Null(escenario.Finales[0].Consumo.Costo);
        Assert.Equal(0.03m, escenario.Finales[1].Consumo.Costo);
    }

    [Fact]
    public async Task RechazoConfirmadoLiberaReservaYConservaDiagnostico()
    {
        var escenario = new EscenarioRouter();
        var servicio = escenario.Servicio(escenario.Contexto(escenario.Politica(), escenario.Modelo()));
        escenario.Adapter.Setup(x => x.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(),
            It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new FalloProveedor("HTTP_400") { RechazoConfirmado = true, Detalle = "Parametro rechazado" });
        var resultado = await servicio.EjecutarAsync(escenario.Solicitud, default);
        Assert.False(resultado.Exito);
        Assert.True(resultado.RechazoConfirmado);
        Assert.Equal("Parametro rechazado", resultado.ErrorDetalle);
        var consumo = Assert.Single(escenario.Finales).Consumo;
        Assert.Equal(0, consumo.Entrada);
        Assert.Equal(0, consumo.Salida);
        Assert.Equal(0m, consumo.Costo);
        Assert.Contains("Parametro rechazado", consumo.Auditoria);
    }

    [Fact]
    public async Task LimiteEsTotalNoPorModelo()
    {
        var escenario = new EscenarioRouter();
        var servicio = escenario.Servicio(escenario.Contexto(escenario.Politica(intentos: 2), escenario.Modelo(), escenario.Modelo()));
        escenario.Adapter.Setup(item => item.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(),
            It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>())).ThrowsAsync(new FalloProveedor("LIMITE_PROVEEDOR", true));
        var resultado = await servicio.EjecutarAsync(escenario.Solicitud, CancellationToken.None);
        Assert.False(resultado.Exito);
        Assert.Equal(2, escenario.Inicios.Count);
        Assert.Equal(2, escenario.Finales.Count);
    }

    [Theory]
    [InlineData("HTTP_500")]
    [InlineData("TRANSPORTE_INDETERMINADO")]
    [InlineData("CREDENCIAL_RECHAZADA")]
    public async Task NoRepiteOperacionesSinGarantia(string codigo)
    {
        var escenario = new EscenarioRouter();
        var servicio = escenario.Servicio(escenario.Contexto(escenario.Politica(), escenario.Modelo()));
        escenario.Adapter.Setup(item => item.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(),
            It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>())).ThrowsAsync(new FalloProveedor(codigo));
        var resultado = await servicio.EjecutarAsync(escenario.Solicitud, CancellationToken.None);
        Assert.Equal(1, resultado.Intentos);
        Assert.Equal(codigo, resultado.ErrorCodigo);
    }

    [Fact]
    public async Task CancelacionPersisteIntentoConTokenIndependiente()
    {
        var escenario = new EscenarioRouter();
        using var cancelacion = new CancellationTokenSource();
        var servicio = escenario.Servicio(escenario.Contexto(escenario.Politica(), escenario.Modelo()));
        escenario.Adapter.Setup(item => item.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(),
            It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>()))
            .Returns<ConexionProveedor, Secreto, PeticionProveedor, CancellationToken>((_, _, _, token) =>
            {
                cancelacion.Cancel();
                return Task.FromCanceled<RespuestaProveedor>(token);
            });
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => servicio.EjecutarAsync(escenario.Solicitud, cancelacion.Token));
        Assert.Equal("CANCELADA", Assert.Single(escenario.Finales).Estado);
    }

    [Fact]
    public async Task TimeoutNoDisparaOtraOperacion()
    {
        var escenario = new EscenarioRouter();
        var servicio = escenario.Servicio(escenario.Contexto(escenario.Politica(), escenario.Modelo()));
        escenario.Adapter.Setup(item => item.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(),
            It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>())).ThrowsAsync(new OperationCanceledException());
        var resultado = await servicio.EjecutarAsync(escenario.Solicitud, CancellationToken.None);
        Assert.Equal("TIMEOUT", resultado.ErrorCodigo);
        Assert.Single(escenario.Inicios);
    }

    [Fact]
    public async Task FalloAuditoriaInicialNoLlamaProveedor()
    {
        var escenario = new EscenarioRouter();
        var servicio = escenario.Servicio(escenario.Contexto(escenario.Politica(), escenario.Modelo()));
        escenario.Repository.Setup(item => item.IniciarAsync(It.IsAny<SolicitudRouter>(), It.IsAny<PoliticaRouter>(),
            It.IsAny<CandidatoModelo>(), It.IsAny<int>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException());
        await Assert.ThrowsAsync<InvalidOperationException>(() => servicio.EjecutarAsync(escenario.Solicitud, CancellationToken.None));
        escenario.Adapter.Verify(item => item.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(),
            It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RespuestaIncompletaConservaConsumoSinReintentar()
    {
        var escenario = new EscenarioRouter();
        var servicio = escenario.Servicio(escenario.Contexto(escenario.Politica(), escenario.Modelo()));
        escenario.Adapter.Setup(item => item.EnviarAsync(It.IsAny<ConexionProveedor>(), It.IsAny<Secreto>(),
            It.IsAny<PeticionProveedor>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RespuestaProveedor("parcial", 10, 20, true, false));
        var resultado = await servicio.EjecutarAsync(escenario.Solicitud, CancellationToken.None);
        Assert.False(resultado.Exito);
        Assert.Equal("INCOMPLETA", Assert.Single(escenario.Finales).Estado);
        Assert.Equal(0.03m, escenario.Finales[0].Consumo.Costo);
    }
}
