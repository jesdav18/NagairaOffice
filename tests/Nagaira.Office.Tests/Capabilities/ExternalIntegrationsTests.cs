using System.Net;
using System.Text.Json;
using Moq;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class ExternalIntegrationsTests
{
    public static readonly ConfiguracionExterna Config = new("https://api.example.test/v1", "NINGUNA", null, 10, 65536, 3);

    [Theory]
    [InlineData("127.0.0.1", false)]
    [InlineData("10.0.0.1", false)]
    [InlineData("169.254.169.254", false)]
    [InlineData("172.16.1.2", false)]
    [InlineData("192.168.1.1", false)]
    [InlineData("100.100.100.200", false)]
    [InlineData("168.63.129.16", false)]
    [InlineData("::1", false)]
    [InlineData("::ffff:127.0.0.1", false)]
    [InlineData("fc00::1", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("2002:7f00:1::", false)]
    [InlineData("8.8.8.8", true)]
    [InlineData("2606:4700:4700::1111", true)]
    public void ClasificaRedSinAccesoLocal(string ip, bool permitido)
    {
        Assert.Equal(permitido, RedExterna.Publica(IPAddress.Parse(ip)));
    }

    [Theory]
    [InlineData("http://example.com")]
    [InlineData("https://user:pass@example.com")]
    [InlineData("file:///secreto")]
    [InlineData("https://example.com/?token=x")]
    public void RechazaDestinosInseguros(string url)
    {
        Assert.Throws<DomainValidationException>(() => RedExterna.Destino(url));
    }

    [Fact]
    public async Task TransporteRealBloqueaLoopbackAntesDeEnviar()
    {
        var secrets = new Mock<ICredencialExterna>();
        secrets.Setup(x => x.ResolverAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);
        var transporte = new TransporteExterno(secrets.Object);
        var config = Config with { UrlBase = "https://127.0.0.1:1" };
        await Assert.ThrowsAnyAsync<Exception>(() => transporte.EnviarAsync(new(Guid.NewGuid(), null, config,
            new Uri(config.UrlBase), "GET", null, new Dictionary<string, string>(), 1024), default));
        await Assert.ThrowsAsync<DomainValidationException>(() => transporte.EnviarAsync(new(Guid.NewGuid(), null, config,
            new Uri("https://otro.example"), "GET", null, new Dictionary<string, string>(), 1024), default));
    }

    [Fact]
    public async Task RestVinculaDestinoAutorizadoYNoAceptaRutaDelModelo()
    {
        var transport = new Mock<ITransporteExterno>();
        PeticionExterna? enviada = null;
        transport.Setup(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PeticionExterna p, CancellationToken _) => { enviada = p; return new(200, "{\"ok\":true}", null); });
        var adapter = new RestAdaptador(transport.Object);
        var context = Contexto();
        Assert.Equal(0.2m, adapter.Validar(context, "USD").CotaCosto);
        var resultado = await adapter.EjecutarAsync(context, "stable-key", default);
        Assert.Equal("https://api.example.test/v1/cuentas/cuenta-1?limite=3", enviada!.Destino.AbsoluteUri);
        Assert.Contains("true", resultado.Json);
        Assert.Equal(0.2m, resultado.Costo);
        var op = Operacion() with { Argumentos = new() { ["cuenta"] = new("PARAMETRO", "limite", null, null) }, Consulta = [] };
        Assert.Throws<DomainValidationException>(() => adapter.Validar(Contexto(op), "USD"));
        await Assert.ThrowsAsync<DomainValidationException>(() => adapter.EjecutarAsync(context with
            { Parametros = "{\"limite\":\"https://destino.oculto\"}" }, "another", default));
        transport.Verify(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData(400, ResultadoFuncional.FalloRecuperable)]
    [InlineData(401, ResultadoFuncional.FalloDefinitivo)]
    [InlineData(403, ResultadoFuncional.FalloDefinitivo)]
    [InlineData(404, ResultadoFuncional.FalloRecuperable)]
    [InlineData(429, ResultadoFuncional.FalloRecuperable)]
    [InlineData(500, ResultadoFuncional.Incierto)]
    public async Task RestDistingueRechazosConfirmadosDeResultadosInciertos(int status, ResultadoFuncional esperado)
    {
        var transport = new Mock<ITransporteExterno>();
        transport.Setup(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new RespuestaExterna(status, """{"error":"causa original"}""", null));
        var resultado = await new RestAdaptador(transport.Object).EjecutarAsync(Contexto(), "op", default);
        Assert.Equal(esperado, resultado.Resultado);
        Assert.Equal("HTTP_" + status, resultado.ErrorCodigo);
        Assert.Contains("causa original", resultado.Json);
    }

    [Fact]
    public void ContratosNoPrometenReintentosNiCostosDesconocidos()
    {
        var adapter = new RestAdaptador(Mock.Of<ITransporteExterno>());
        Assert.False(((IAdaptadorHerramienta)adapter).PermiteRepetirLectura);
        Assert.Throws<DomainValidationException>(() => adapter.Validar(Contexto(Operacion() with { Moneda = "EUR" }), "USD"));
        Assert.Throws<DomainValidationException>(() => adapter.Validar(Contexto(Operacion() with { Ruta = "../private" }), "USD"));
        Assert.Throws<DomainValidationException>(() => adapter.Validar(Contexto(Operacion() with { Ruta = "//otro.example" }), "USD"));
        Assert.Throws<DomainValidationException>(() => adapter.Validar(Contexto(Operacion() with { Ruta = "cuentas/%2e%2e/private" }), "USD"));
    }

    [Fact]
    public async Task McpInicializaSesionConservaCorrelacionYEjecutaToolCall()
    {
        var requests = new List<PeticionExterna>();
        var transport = new Mock<ITransporteExterno>();
        transport.Setup(x => x.EnviarAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((PeticionExterna p, CancellationToken _) =>
            {
                requests.Add(p);
                using var doc = JsonDocument.Parse(p.Cuerpo!);
                var method = doc.RootElement.GetProperty("method").GetString();
                if (method == "notifications/initialized") return new RespuestaExterna(202, "", null);
                var id = doc.RootElement.GetProperty("id").GetString();
                object result = method == "initialize" ? new { protocolVersion = ClienteMcp.Version, capabilities = new { tools = new { } } }
                    : (object)new { content = new[] { new { type = "text", text = "resultado externo" } }, isError = false };
                return new(200, JsonSerializer.Serialize(new { jsonrpc = "2.0", id, result }), "session-1");
            });
        var schema = "{\"type\":\"object\",\"properties\":{\"cuenta\":{\"type\":\"string\"},\"limite\":{\"type\":\"integer\"}},\"required\":[\"cuenta\"]}";
        var op = Operacion() with { Metodo = null, Ruta = null, HerramientaRemota = "consultar", EsquemaRemoto = schema };
        var adapter = new McpAdaptador(new ClienteMcp(transport.Object));
        var result = await adapter.EjecutarAsync(Contexto(op) with { Adaptador = "MCP_HTTP" }, "operation", default);
        Assert.Contains("resultado externo", result.Json);
        Assert.Equal(3, requests.Count);
        Assert.Equal("session-1", requests[2].Cabeceras["Mcp-Session-Id"]);
        Assert.Equal(ClienteMcp.Version, requests[2].Cabeceras["MCP-Protocol-Version"]);
        Assert.Contains("cuenta-1", requests[2].Cuerpo);
        Assert.DoesNotContain("account:", requests[2].Cuerpo);
        Assert.False(((IAdaptadorHerramienta)adapter).PermiteRepetirLectura);
    }

    [Fact]
    public void OpenApiImportaReferenciasLocalesSinConcederAccesos()
    {
        const string doc = """
            {"openapi":"3.1.0","paths":{"/cuentas/{cuenta}":{"get":{"operationId":"leer","parameters":[
            {"name":"cuenta","in":"path","required":true,"schema":{"type":"string"}},
            {"name":"limite","in":"query","schema":{"$ref":"#/components/schemas/Limite"}}]}}},
            "components":{"schemas":{"Limite":{"type":"integer","minimum":1}}}}
            """;
        var operacion = Assert.Single(ImportadorOpenApi.Importar(doc, 65536));
        Assert.Throws<DomainValidationException>(() => ImportadorOpenApi.Importar(doc, 20));
        var config = JsonSerializer.Deserialize<OperacionExterna>(operacion.ConfiguracionOperacion, ConfiguracionExterna.Json)!;
        Assert.Equal("RECURSO", config.Argumentos["cuenta"].Origen);
        Assert.Equal("", config.Moneda);
        Assert.DoesNotContain("cuenta", operacion.EsquemaEntrada);
        Assert.Throws<DomainValidationException>(() => ImportadorOpenApi.Importar(doc.Replace("#/components/schemas/Limite", "https://otro.example/schema")));
        Assert.Throws<DomainValidationException>(() => ImportadorOpenApi.Importar(doc.Replace("\"type\":\"integer\",\"minimum\":1", "\"$ref\":\"#/components/schemas/Limite\"")));
    }

    public static OperacionExterna Operacion() => new("GET", "cuentas/{cuenta}", null, new()
    {
        ["cuenta"] = new("RECURSO", "origen", "/id", null),
        ["limite"] = new("PARAMETRO", "limite", null, null)
    }, ["limite"], [], null, null, 0.2m, "USD");

    private static ContextoHerramienta Contexto(OperacionExterna? op = null)
    {
        var oficina = Guid.NewGuid();
        var resource = RecursoTrabajo.Crear(oficina, Guid.NewGuid(), new("cuenta", "Cuenta", null, "cuentas", "account:cuenta-1",
            "{\"id\":\"cuenta-1\"}", null, null, null, null), DateTimeOffset.UtcNow);
        var action = AccionHerramienta.Crear(oficina, Guid.NewGuid(), new(Guid.NewGuid(), "read", 1, "Leer", "Leer cuenta",
            "{\"type\":\"object\"}", "{\"type\":\"object\"}", JsonSerializer.Serialize(op ?? Operacion(), ConfiguracionExterna.Json),
            "{\"origen\":{\"tipos\":[\"cuentas\"],\"modoAcceso\":\"LECTURA\"}}", true, false, Guid.NewGuid(), "LECTURA", "SIN_GARANTIA", 10, 65536), DateTimeOffset.UtcNow);
        var configuracion = JsonSerializer.Serialize(new { conexion = new { Configuracion = JsonSerializer.Serialize(Config, ConfiguracionExterna.Json) } });
        var autorizacion = AutorizacionHerramientas.Evaluar([], new(oficina, Guid.NewGuid(), action.PermisoRequeridoId,
            action.HerramientaId, action.Id, resource.Id, null, "LECTURA"), DateTimeOffset.UtcNow);
        return new(oficina, Guid.NewGuid(), action, "{\"limite\":3}", [new(resource, new(resource.Id, "origen", "LECTURA"), autorizacion)],
            "REST", configuracion, "hash", "PERMITIDO", "{}");
    }
}
