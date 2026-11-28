using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Router;

public sealed class SeleccionModeloTests
{
    [Fact]
    public void ConsideraHistorialEInstruccionesEnLaVentanaDeContexto()
    {
        var escenario = new EscenarioRouter();
        var policy = escenario.Politica();
        var small = escenario.Modelo() with { VentanaContexto = 1000 };
        var large = escenario.Modelo() with { VentanaContexto = 10000 };
        var request = escenario.Solicitud with { Instrucciones = new string('a', 600), Mensajes = [new("user", new string('b', 600)), new("assistant", "previa"), new("user", "actual")] };
        var result = new SeleccionModelo().Ordenar(request, escenario.Contexto(policy, small, large), policy, "USD");
        Assert.Equal(large.Id, Assert.Single(result).Id);
    }

    [Fact]
    public void ExigeTodasLasCapacidadesAdicionales()
    {
        var escenario = new EscenarioRouter();
        var politica = escenario.Politica();
        var compatible = escenario.Modelo() with { Capacidades = new HashSet<string> { "TEXTO", "RAZONAMIENTO" } };
        var solicitud = escenario.Solicitud with { Capacidades = ["TEXTO", "RAZONAMIENTO"] };
        var resultado = new SeleccionModelo().Ordenar(solicitud,
            escenario.Contexto(politica, escenario.Modelo(), compatible), politica, "USD");
        Assert.Equal(compatible.Id, Assert.Single(resultado).Id);
    }

    [Theory]
    [InlineData("CALIDAD", 0)]
    [InlineData("ECONOMIA", 1)]
    [InlineData("EQUILIBRADO", 1)]
    [InlineData("PRIORIDAD", 2)]
    public void OrdenaSegunCriterio(string estrategia, int esperado)
    {
        var escenario = new EscenarioRouter();
        var modelos = new[] { escenario.Modelo(3, 10, 10), escenario.Modelo(2, 9, 1), escenario.Modelo(1, 2, 2) };
        var politica = escenario.Politica(estrategia);
        var resultado = new SeleccionModelo().Ordenar(escenario.Solicitud, escenario.Contexto(politica, modelos), politica, "USD");
        Assert.Equal(modelos[esperado].Id, resultado[0].Id);
    }

    [Fact]
    public void HeredaOficinaYAgenteTienePrecedencia()
    {
        var escenario = new EscenarioRouter();
        var oficina = escenario.Politica();
        var agente = escenario.Politica("CALIDAD");
        var contexto = escenario.Contexto(oficina);
        var seleccion = new SeleccionModelo();
        Assert.Equal(oficina, seleccion.ResolverPolitica(contexto));
        Assert.Equal(agente, seleccion.ResolverPolitica(contexto with { PoliticaAgente = agente }));
        Assert.Throws<DomainValidationException>(() => seleccion.ResolverPolitica(contexto with { PoliticaOficina = null }));
    }

    [Fact]
    public void ExcluyeInactivosNoAutorizadosIncompatiblesYLimites()
    {
        var escenario = new EscenarioRouter();
        var valido = escenario.Modelo();
        var modelos = new[]
        {
            valido,
            escenario.Modelo() with { Activo = false },
            escenario.Modelo() with { Autorizado = false },
            escenario.Modelo() with { Capacidades = new HashSet<string>() },
            escenario.Modelo() with { MaxTokensSalida = 50 },
            escenario.Modelo() with { Credencial = valido.Credencial with { ProveedorId = Guid.NewGuid() } }
        };
        var politica = escenario.Politica();
        Assert.Equal(valido, Assert.Single(new SeleccionModelo().Ordenar(escenario.Solicitud,
            escenario.Contexto(politica, modelos), politica, "USD")));
    }

    [Theory]
    [InlineData("CALIDAD")]
    [InlineData("ECONOMIA")]
    [InlineData("EQUILIBRADO")]
    public void DatosDesconocidosNoObtienenPuntuaciones(string estrategia)
    {
        var escenario = new EscenarioRouter();
        var modelo = escenario.Modelo() with { Calidad = null, PrecioEntrada = null };
        var politica = escenario.Politica(estrategia);
        Assert.Throws<DomainValidationException>(() => new SeleccionModelo().Ordenar(escenario.Solicitud,
            escenario.Contexto(politica, modelo), politica, "USD"));
    }

    [Fact]
    public void NoComparaMonedasDistintas()
    {
        var escenario = new EscenarioRouter();
        var politica = escenario.Politica("ECONOMIA");
        var modelo = escenario.Modelo() with { Moneda = "EUR" };
        Assert.Throws<DomainValidationException>(() => new SeleccionModelo().Ordenar(escenario.Solicitud,
            escenario.Contexto(politica, modelo), politica, "USD"));
    }

    [Fact]
    public void DesempateEsEstableSinDependerDelOrdenDeEntrada()
    {
        var escenario = new EscenarioRouter();
        var primero = escenario.Modelo();
        var segundo = escenario.Modelo();
        var politica = escenario.Politica();
        var seleccion = new SeleccionModelo();
        var a = seleccion.Ordenar(escenario.Solicitud, escenario.Contexto(politica, primero, segundo), politica, "USD");
        var b = seleccion.Ordenar(escenario.Solicitud, escenario.Contexto(politica, segundo, primero), politica, "USD");
        Assert.Equal(a, b);
    }

    [Fact]
    public void RechazaContextoYCredencialesDeOtraOficina()
    {
        var escenario = new EscenarioRouter();
        var politica = escenario.Politica();
        var modelo = escenario.Modelo();
        var contexto = escenario.Contexto(politica, modelo);
        var seleccion = new SeleccionModelo();
        Assert.Throws<DomainValidationException>(() => seleccion.Ordenar(escenario.Solicitud,
            contexto with { OficinaId = Guid.NewGuid() }, politica, "USD"));
        var ajeno = modelo with { Credencial = modelo.Credencial with { OficinaId = Guid.NewGuid() } };
        Assert.Throws<DomainValidationException>(() => seleccion.Ordenar(escenario.Solicitud,
            escenario.Contexto(politica, ajeno), politica, "USD"));
    }

    [Fact]
    public void ConsumoDesconocidoOCacheNoInventaCosto()
    {
        var escenario = new EscenarioRouter();
        var seleccion = new SeleccionModelo();
        Assert.Null(seleccion.CalcularConsumo(escenario.Modelo(), new RespuestaProveedor("ok", null, 10)).Costo);
        Assert.Null(seleccion.CalcularConsumo(escenario.Modelo(), new RespuestaProveedor("ok", 10, 10, false)).Costo);
        Assert.Equal(0.03m, seleccion.CalcularConsumo(escenario.Modelo(), new RespuestaProveedor("ok", 10, 20)).Costo);
    }
}
