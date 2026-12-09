using System.Text.Json;
using Nagaira.Office.Features.AgentRuntime.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class ReferenciasRuntimeTests
{
    [Fact]
    public void ContratoVisibleNoExigeIdentidadesQueResuelveElServidor()
    {
        const string contrato = """{"type":"object","required":["recursoId","repositorioId"],"properties":{"recursoId":{"type":"string"},"repositorioId":{"type":"string"},"directorio":{"type":"string"}},"additionalProperties":false}""";
        var visible = ResolverReferenciaRuntime.EsquemaParametros(contrato, "DOCKER", ["espacio", "repositorio"]).ToJsonString();
        Assert.DoesNotContain("recursoId", visible);
        Assert.DoesNotContain("repositorioId", visible);
        Assert.Contains("directorio", visible);
        Nagaira.Office.Features.InvocacionesHerramientas.Domain.EsquemaHerramienta.Validar(visible, "{}");
        Assert.Contains("recursoId", ResolverReferenciaRuntime.EsquemaParametros(contrato, "REST", ["espacio"]).ToJsonString());
        Assert.Contains("recursoId", contrato);
    }

    private readonly Guid accion = Guid.NewGuid();
    private readonly Guid entorno = Guid.NewGuid();
    private readonly Guid espacio = Guid.NewGuid();
    private readonly Guid repositorio = Guid.NewGuid();

    private string Entrada(bool ambigua = false) => JsonSerializer.Serialize(new
    {
        herramientas = new[] { new {
            referencia = "h1", accionId = accion, entornoId = entorno, adaptador = "DOCKER",
            recursosPorRol = new[] {
                new { rol = "espacio", recursos = new[] { new { referencia = "r1", recursoId = espacio, modoAcceso = "LECTURA_ESCRITURA" } } },
                new { rol = "repositorio", recursos = (ambigua
                    ? new[] { new { referencia = "r1", recursoId = repositorio, modoAcceso = "LECTURA" }, new { referencia = "r2", recursoId = Guid.NewGuid(), modoAcceso = "LECTURA" } }
                    : new[] { new { referencia = "r1", recursoId = repositorio, modoAcceso = "LECTURA" } }) }
            }
        } }
    });

    [Fact]
    public void ResuelveClonSinIdentificadoresDelModelo()
    {
        var decision = DecisionRuntime.Leer("""{"accion":"herramienta","referencia":"h1","parametros":{"directorio":"Naga"}}""", Entrada())!;
        Assert.Equal(accion, decision.AccionId);
        Assert.Equal(entorno, decision.EntornoId);
        Assert.Equal(espacio, decision.Parametros.GetProperty("recursoId").GetGuid());
        Assert.Equal(repositorio, decision.Parametros.GetProperty("repositorioId").GetGuid());
        Assert.Equal(2, decision.Recursos.Length);
    }

    [Theory]
    [InlineData("""{"accion":"herramienta","referencia":"h2","parametros":{}}""")]
    [InlineData("""{"accion":"herramienta","referencia":"h1","parametros":{"recursoId":"otro"}}""")]
    [InlineData("""{"accion":"herramienta","referencia":"h1","parametros":{},"seleccion":{"espacio":"r9"}}""")]
    [InlineData("""{"accion":"herramienta","referencia":"h1","parametros":{},"seleccion":{"inexistente":"r1"}}""")]
    public void RechazaReferenciasFueraDelCatalogoYParametrosManipulados(string respuesta)
    {
        Assert.Throws<DomainValidationException>(() => DecisionRuntime.Leer(respuesta, Entrada()));
    }

    [Fact]
    public void AmbiguedadExigeSeleccionExplicita()
    {
        var entrada = Entrada(true);
        Assert.Throws<DomainValidationException>(() => DecisionRuntime.Leer("""{"accion":"herramienta","referencia":"h1","parametros":{}}""", entrada));
        var decision = DecisionRuntime.Leer("""{"accion":"herramienta","referencia":"h1","parametros":{},"seleccion":{"repositorio":"r1"}}""", entrada)!;
        Assert.Equal(repositorio, decision.Parametros.GetProperty("repositorioId").GetGuid());
    }

    [Fact]
    public void FalloAntesDeIniciarLiberaReservaYNoEsIncierto()
    {
        var i = InvocacionHerramienta.Preparar(Guid.NewGuid(), Guid.NewGuid(), accion, entorno, 1, "prueba", "hash", Guid.NewGuid(), Guid.NewGuid(), "evidencia", "PERMITIDO", DateTimeOffset.UtcNow);
        var token = i.Iniciar(DateTimeOffset.UtcNow, 60, 1, "USD");
        Assert.Throws<DomainValidationException>(() => i.FallarSinIniciar(Guid.NewGuid(), DateTimeOffset.UtcNow));
        i.FallarSinIniciar(token, DateTimeOffset.UtcNow);
        Assert.Equal("FALLIDA", i.Estado);
        Assert.Equal(0, i.CostoContabilizado);
        Assert.Null(i.TokenArrendamiento);
    }
}
