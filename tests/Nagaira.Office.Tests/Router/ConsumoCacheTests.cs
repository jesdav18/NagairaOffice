using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Tests.Router;

public sealed class ConsumoCacheTests
{
    [Fact]
    public void LiquidaLecturaYEscrituraCacheSinContarEntradaDosVeces()
    {
        var modelo = new EscenarioRouter().Modelo() with
        {
            PrecioEntrada = 0.1m, PrecioSalida = 0.5m, UnidadPrecioTokens = 1_000_000,
            MultiplicadorCacheLectura = 0.1m, MultiplicadorCacheEscritura = 1.25m
        };
        var respuesta = new RespuestaProveedor("ok", 1000, 100, false)
        {
            TokensCacheLectura = 600, TokensCacheEscritura = 200,
            UsoOriginal = """{"input_tokens":1000}""", Identificador = "response-real-id"
        };
        var consumo = new SeleccionModelo().CalcularConsumo(modelo, respuesta);
        Assert.Equal(0.000101m, consumo.Costo);
        Assert.Contains("600", consumo.Auditoria);
        Assert.Equal(respuesta.Identificador, consumo.IdentificadorProveedor);
        Assert.Equal(1.25m, modelo.CotaMultiplicadorEntrada);
    }

    [Fact]
    public void NoInventaCostoSinTarifaOConUsoInconsistente()
    {
        var modelo = new EscenarioRouter().Modelo();
        var respuesta = new RespuestaProveedor("ok", 100, 10, false) { TokensCacheLectura = 50 };
        Assert.Null(new SeleccionModelo().CalcularConsumo(modelo, respuesta).Costo);
        modelo = modelo with { MultiplicadorCacheLectura = 0.1m };
        Assert.Null(new SeleccionModelo().CalcularConsumo(modelo, respuesta with { TokensCacheLectura = 200 }).Costo);
        Assert.Null(new SeleccionModelo().CalcularConsumo(modelo with { MaxEntradaTarifa = 50 }, respuesta).Costo);
        Assert.Null(new SeleccionModelo().CalcularConsumo(modelo, respuesta with { TokensEntrada = null }).Costo);
        Assert.Null(new SeleccionModelo().CalcularConsumo(modelo, new("ok", -1, 1)).Costo);
    }
}
