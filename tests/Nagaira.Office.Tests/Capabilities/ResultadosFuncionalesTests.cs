using Nagaira.Office.Features.EjecucionAislada.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class ResultadosFuncionalesTests
{
    [Theory]
    [InlineData("""{"correcto":true,"datos":{"contenido":"real"}}""", ResultadoFuncional.Exito)]
    [InlineData("""{"correcto":false,"error":"Is a directory"}""", ResultadoFuncional.FalloRecuperable)]
    [InlineData("""{"correcto":true,"datos":{"codigoSalida":1,"error":"git fallo"}}""", ResultadoFuncional.FalloRecuperable)]
    [InlineData("""{"correcto":true,"datos":{"codigoSalida":-1,"tiempoAgotado":true}}""", ResultadoFuncional.Incierto)]
    [InlineData("""{"datos":{}}""", ResultadoFuncional.Incierto)]
    public void NoConfundeRespuestaDelProcesoConExito(string json, ResultadoFuncional esperado)
    {
        var resultado = DockerAdaptador.Interpretar(json, 0);
        Assert.Equal(esperado, resultado.Resultado);
        Assert.Equal(json, resultado.Json);
        if (esperado != ResultadoFuncional.Exito) Assert.NotNull(resultado.Motivo);
    }

    [Theory]
    [InlineData(ResultadoFuncional.Exito, "COMPLETADA")]
    [InlineData(ResultadoFuncional.FalloRecuperable, "FALLIDA")]
    [InlineData(ResultadoFuncional.FalloDefinitivo, "FALLIDA")]
    [InlineData(ResultadoFuncional.Incierto, "INCIERTA")]
    public void PersisteResultadoGenericoIndependienteDeCosto(ResultadoFuncional resultado, string estado)
    {
        var i = InvocacionHerramienta.Preparar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null,
            1, "clave", "hash", Guid.NewGuid(), Guid.NewGuid(), "{}", "PERMITIDO", DateTimeOffset.UtcNow);
        var token = i.Iniciar(DateTimeOffset.UtcNow, 30, 1, "USD");
        var artefacto = Guid.NewGuid();
        i.RegistrarResultado(token, artefacto, 0.1m, null, resultado, "ERROR_ORIGINAL", "Motivo original", DateTimeOffset.UtcNow);
        Assert.Equal(estado, i.Estado);
        Assert.Equal(resultado, i.LeerResultado());
        Assert.Equal("Motivo original", i.LeerMotivo());
        Assert.Equal(artefacto, i.ResultadoArtefactoId);
        Assert.Equal("LIQUIDADA", i.EstadoReserva);
    }

    [Fact]
    public void FallaRepetidaSinProgresoSeDetectaInclusoSiAlternaParametros()
    {
        var fallo = new ObservacionOperacion("a", "ENOENT", ResultadoFuncional.FalloRecuperable);
        Assert.True(RepeticionSinProgreso.Detectar("a", [fallo, fallo with { Hash = "b" }, fallo, fallo], 2));
        Assert.False(RepeticionSinProgreso.Detectar("a", [fallo, fallo], 2));
        Assert.False(RepeticionSinProgreso.Detectar("c", [fallo, fallo, fallo], 2));
        Assert.False(RepeticionSinProgreso.Detectar("a", [fallo, fallo, fallo with { Resultado = "EISDIR" }], 2));
    }

    [Fact]
    public void NuevaEvidenciaLecturasYFallosTransitoriosNoSeConfundenConBucle()
    {
        var fallo = new ObservacionOperacion("a", "ENOENT", ResultadoFuncional.FalloRecuperable);
        var lectura = new ObservacionOperacion("b", "contenido", ResultadoFuncional.Exito);
        Assert.False(RepeticionSinProgreso.Detectar("a", [fallo, fallo, lectura, fallo], 2));
        Assert.False(RepeticionSinProgreso.Detectar("b", [lectura, lectura, lectura, lectura], 2));
        Assert.False(RepeticionSinProgreso.Detectar("a", Enumerable.Repeat(fallo with { ReintentoTransitorio = true }, 10), 2));
    }
}
