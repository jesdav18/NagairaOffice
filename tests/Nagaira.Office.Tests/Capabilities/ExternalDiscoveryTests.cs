using System.Text.Json;
using Moq;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class ExternalDiscoveryTests
{
    [Fact]
    public async Task DescubrePaginadoSinGuardarAccionesYValidaOutputSchema()
    {
        var oficina = Guid.NewGuid();
        var conexion = ConexionHerramienta.Crear(oficina, Guid.NewGuid(), new("mcp", "MCP", null, "MCP_HTTP",
            JsonSerializer.Serialize(ExternalIntegrationsTests.Config, ConfiguracionExterna.Json), null), DateTimeOffset.UtcNow);
        var repo = new Mock<IDescubrimientoRepository>();
        repo.Setup(x => x.ObtenerAsync(oficina, conexion.Id, It.IsAny<CancellationToken>())).ReturnsAsync(conexion);
        var transporte = new Mock<ITransporteExterno>();
        var paginas = 0;
        transporte.Setup(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PeticionExterna p, CancellationToken _) =>
            {
                using var request = JsonDocument.Parse(p.Cuerpo!);
                var method = request.RootElement.GetProperty("method").GetString();
                if (method == "notifications/initialized") return new RespuestaExterna(202, "", null);
                object result;
                if (method == "initialize") result = new { protocolVersion = ClienteMcp.Version, capabilities = new { tools = new { } } };
                else
                {
                    paginas++;
                    result = new { tools = new object[] { new { name = "tool-" + paginas,
                        inputSchema = new { type = "object" }, outputSchema = new { type = "object" } },
                        new { name = "unsupported-" + paginas, inputSchema = new { anyOf = new[] { new { type = "string" } } } } }, nextCursor = paginas == 1 ? "next" : null };
                }
                return new(200, JsonSerializer.Serialize(new { jsonrpc = "2.0", id = request.RootElement.GetProperty("id").GetString(), result }), "session");
            });
        var acceso = new Mock<IAccesoCatalogo>();
        var service = new DescubrimientoAppService(repo.Object, acceso.Object, new ClienteMcp(transporte.Object));
        var discovered = await service.DescubrirAsync(oficina, conexion.Id, default);
        Assert.Equal(4, discovered.Count);
        Assert.Equal(2, discovered.Count(x => x.Incompatibilidad is not null));
        Assert.Contains("structuredContent", discovered[0].EsquemaSalida);
        Assert.Equal("", JsonSerializer.Deserialize<OperacionExterna>(discovered[0].ConfiguracionOperacion, ConfiguracionExterna.Json)!.Moneda);
        repo.Verify(x => x.RegistrarAsync(oficina, conexion.Id, conexion.Revision, true, It.IsAny<CancellationToken>()), Times.Once);
        acceso.Verify(x => x.ExigirAsync(oficina, true, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task SinAccesoNoConsultaConexionNiServidor()
    {
        var acceso = new Mock<IAccesoCatalogo>();
        acceso.Setup(x => x.ExigirAsync(It.IsAny<Guid?>(), true, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new AccesoDenegadoException("Sin acceso"));
        var repo = new Mock<IDescubrimientoRepository>(MockBehavior.Strict);
        var transport = new Mock<ITransporteExterno>(MockBehavior.Strict);
        var service = new DescubrimientoAppService(repo.Object, acceso.Object, new ClienteMcp(transport.Object));
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => service.DescubrirAsync(Guid.NewGuid(), Guid.NewGuid(), default));
        repo.VerifyNoOtherCalls();
        transport.VerifyNoOtherCalls();
    }
}
