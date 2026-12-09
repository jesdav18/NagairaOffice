using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Router.Infrastructure.Providers;

namespace Nagaira.Office.Tests.Router;

public sealed class AdaptadoresTests
{
    [Theory]
    [InlineData("final_answer", true)]
    [InlineData("commentary", false)]
    public async Task OpenAiNoConcatenaComentariosConDecisionFinal(string fase, bool completa)
    {
        var body = """
            {"status":"completed","output":[
              {"type":"message","phase":"commentary","content":[{"type":"output_text","text":"{\"accion\":\"otra\"}"}]},
              {"type":"message","phase":"__FASE__","content":[{"type":"output_text","text":"{\"accion\":"},{"type":"output_text","text":"\"esperar\"}"}]}
            ],"usage":{"input_tokens":10,"output_tokens":20}}
            """.Replace("__FASE__", fase);
        var handler = new Handler(_ => Task.FromResult(Respuesta(body)));
        var (provider, connection) = Crear("OPENAI", handler);
        var result = await provider.EnviarAsync(connection, new Secreto("test"), new PeticionProveedor("modelo", "JSON", 100) { ObjetoJson = true }, default);
        Assert.Equal(completa, result.Completa);
        Assert.Equal(completa ? "{\"accion\":\"esperar\"}" : "", result.Texto);
        Assert.Contains("commentary", result.MetadatosRespuesta);
        Assert.DoesNotContain("otra", result.MetadatosRespuesta);
        Assert.Equal(20, result.TokensSalida);
    }

    [Theory]
    [InlineData("OPENAI")]
    [InlineData("ANTHROPIC")]
    [InlineData("GEMINI")]
    public async Task ConservaRolesHistorialEInstrucciones(string codigo)
    {
        string? body = null;
        var handler = new Handler(async request =>
        {
            body = await request.Content!.ReadAsStringAsync();
            return Respuesta("{}");
        });
        var (provider, connection) = Crear(codigo, handler);
        await provider.EnviarAsync(connection, new Secreto("test"), new PeticionProveedor("modelo", "actual", 100,
            "instruccion permanente", [new("user", "anterior"), new("assistant", "respuesta previa"), new("user", "actual")]), default);
        using var json = System.Text.Json.JsonDocument.Parse(body!);
        var root = json.RootElement;
        var messages = root.GetProperty(codigo == "OPENAI" ? "input" : codigo == "ANTHROPIC" ? "messages" : "contents");
        Assert.Equal(3, messages.GetArrayLength());
        Assert.Equal("user", messages[0].GetProperty("role").GetString());
        Assert.Equal(codigo == "GEMINI" ? "model" : "assistant", messages[1].GetProperty("role").GetString());
        Assert.Contains("instruccion permanente", body);
        Assert.Contains("respuesta previa", body);
    }

    [Theory]
    [InlineData("OPENAI", "{\"status\":\"completed\",\"output\":[{\"type\":\"message\",\"content\":[{\"type\":\"output_text\",\"text\":\"hola\"}]}],\"usage\":{\"input_tokens\":10,\"output_tokens\":20}}")]
    [InlineData("ANTHROPIC", "{\"stop_reason\":\"end_turn\",\"content\":[{\"type\":\"text\",\"text\":\"hola\"}],\"usage\":{\"input_tokens\":10,\"output_tokens\":20}}")]
    [InlineData("GEMINI", "{\"candidates\":[{\"finishReason\":\"STOP\",\"content\":{\"parts\":[{\"text\":\"hola\"}]}}],\"usageMetadata\":{\"promptTokenCount\":10,\"candidatesTokenCount\":15,\"thoughtsTokenCount\":5}}")]
    public async Task TraduceTextoConsumoYAutenticacion(string codigo, string json)
    {
        string? cuerpo = null;
        var handler = new Handler(async request =>
        {
            cuerpo = await request.Content!.ReadAsStringAsync();
            Assert.DoesNotContain("secreto", request.RequestUri!.ToString());
            Assert.DoesNotContain("secreto", cuerpo);
            Assert.True(request.Headers.Authorization?.Parameter == "secreto"
                || request.Headers.TryGetValues("x-goog-api-key", out var claves) && claves.Single() == "secreto");
            return Respuesta(json);
        });
        var (proveedor, conexion) = Crear(codigo, handler);
        var resultado = await proveedor.EnviarAsync(conexion, new Secreto("secreto"), new PeticionProveedor("modelo", "entrada", 100), CancellationToken.None);
        Assert.Equal("hola", resultado.Texto);
        Assert.Equal(10, resultado.TokensEntrada);
        Assert.Equal(20, resultado.TokensSalida);
        Assert.True(resultado.Completa);
        Assert.Contains("entrada", cuerpo);
    }

    [Theory]
    [InlineData(429, true)]
    [InlineData(500, false)]
    [InlineData(401, false)]
    public async Task ErroresNoExponenCuerpoNiPermitenRepeticionesInseguras(int status, bool seguro)
    {
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = new StringContent("secreto-del-proveedor")
        }));
        var (proveedor, conexion) = Crear("OPENAI", handler);
        var fallo = await Assert.ThrowsAsync<FalloProveedor>(() => proveedor.EnviarAsync(conexion,
            new Secreto("secreto"), new PeticionProveedor("modelo", "hola", 10), CancellationToken.None));
        Assert.Equal(seguro, fallo.ReintentableSeguro);
        Assert.DoesNotContain("secreto-del-proveedor", fallo.ToString());
    }

    [Fact]
    public async Task UrlAlteradaNuncaRecibeCredencial()
    {
        var handler = new Handler(_ => throw new InvalidOperationException("No debe enviar"));
        var (proveedor, conexion) = Crear("OPENAI", handler);
        var fallo = await Assert.ThrowsAsync<FalloProveedor>(() => proveedor.EnviarAsync(conexion with { UrlBase = "https://otro.invalid/" },
            new Secreto("secreto"), new PeticionProveedor("modelo", "hola", 10), CancellationToken.None));
        Assert.Equal("DESTINO_NO_AUTORIZADO", fallo.Codigo);
        Assert.Equal(0, handler.Llamadas);
    }

    [Fact]
    public async Task CatalogoOpenAiNoInventaCapacidadesPreciosNiLimites()
    {
        var handler = new Handler(_ => Task.FromResult(Respuesta("{\"data\":[{\"id\":\"modelo\"}]}")));
        var (proveedor, conexion) = Crear("OPENAI", handler);
        var modelo = Assert.Single(await proveedor.DescubrirAsync(conexion, new Secreto("secreto"), CancellationToken.None));
        Assert.Null(modelo.Capacidades);
        Assert.Null(modelo.VentanaContexto);
        Assert.Null(modelo.MaxTokensSalida);
    }

    [Theory]
    [InlineData("ANTHROPIC", "{\"data\":[{\"id\":\"a\",\"max_input_tokens\":1000,\"capabilities\":{\"image_input\":{\"supported\":true}}}],\"has_more\":true,\"last_id\":\"a\"}", "{\"data\":[{\"id\":\"b\"}],\"has_more\":false}")]
    [InlineData("GEMINI", "{\"models\":[{\"name\":\"models/a\",\"supportedGenerationMethods\":[\"generateContent\"],\"inputTokenLimit\":1000}],\"nextPageToken\":\"siguiente\"}", "{\"models\":[{\"name\":\"models/b\"}]}")]
    public async Task DescubrimientoRecorrePaginas(string codigo, string primera, string segunda)
    {
        var pagina = 0;
        var handler = new Handler(_ => Task.FromResult(Respuesta(pagina++ == 0 ? primera : segunda)));
        var (proveedor, conexion) = Crear(codigo, handler);
        var modelos = await proveedor.DescubrirAsync(conexion, new Secreto("secreto"), CancellationToken.None);
        Assert.Equal(2, modelos.Count);
        Assert.Equal(1000, modelos[0].VentanaContexto);
        Assert.NotEmpty(modelos[0].Capacidades!);
        Assert.Null(modelos[1].Capacidades);
    }

    [Fact]
    public async Task CatalogoConCursorRepetidoFallaSinPersistirParcial()
    {
        var handler = new Handler(_ => Task.FromResult(Respuesta("{\"models\":[],\"nextPageToken\":\"repetido\"}")));
        var (proveedor, conexion) = Crear("GEMINI", handler);
        var fallo = await Assert.ThrowsAsync<FalloProveedor>(() => proveedor.DescubrirAsync(conexion, new Secreto("secreto"), CancellationToken.None));
        Assert.Equal("PAGINACION_INVALIDA", fallo.Codigo);
    }

    [Fact]
    public async Task TokensAusentesSeConservanDesconocidos()
    {
        var handler = new Handler(_ => Task.FromResult(Respuesta("{\"status\":\"incomplete\",\"usage\":{\"output_tokens\":12}}")));
        var (proveedor, conexion) = Crear("OPENAI", handler);
        var resultado = await proveedor.EnviarAsync(conexion, new Secreto("secreto"), new PeticionProveedor("modelo", "hola", 12), CancellationToken.None);
        Assert.Null(resultado.TokensEntrada);
        Assert.Equal(12, resultado.TokensSalida);
        Assert.False(resultado.Completa);
    }

    [Fact]
    public async Task OpenAiUsaJsonSoloSiSeSolicitaYConservaDesglose()
    {
        string? cuerpo = null;
        var handler = new Handler(async request =>
        {
            cuerpo = await request.Content!.ReadAsStringAsync();
            return Respuesta("""{"id":"resp-test","status":"completed","output":[{"type":"message","content":[{"type":"output_text","text":"{}"}]}],"usage":{"input_tokens":100,"output_tokens":4,"input_tokens_details":{"cached_tokens":60,"cache_write_tokens":20}}}""");
        });
        var (proveedor, conexion) = Crear("OPENAI", handler);
        var respuesta = await proveedor.EnviarAsync(conexion, new Secreto("privado"),
            new PeticionProveedor("modelo", "JSON", 50) { ObjetoJson = true }, default);
        using var json = System.Text.Json.JsonDocument.Parse(cuerpo!);
        Assert.Equal("json_object", json.RootElement.GetProperty("text").GetProperty("format").GetProperty("type").GetString());
        Assert.Equal(60, respuesta.TokensCacheLectura);
        Assert.Equal(20, respuesta.TokensCacheEscritura);
        Assert.Equal("resp-test", respuesta.Identificador);
        Assert.Contains("cache_write_tokens", respuesta.UsoOriginal);
        await proveedor.EnviarAsync(conexion, new Secreto("privado"), new("modelo", "texto", 50), default);
        using var normal = System.Text.Json.JsonDocument.Parse(cuerpo!);
        Assert.False(normal.RootElement.TryGetProperty("text", out _));
    }

    [Fact]
    public async Task RechazoConservaDetalleSeguroYSoloRechazosLiquidanCero()
    {
        var handler = new Handler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.BadRequest)
        {
            Content = new StringContent("""{"error":{"type":"invalid_request_error","param":"input","message":"Se requiere JSON; credencial=privado"}}""")
        }));
        var (proveedor, conexion) = Crear("OPENAI", handler);
        var error = await Assert.ThrowsAsync<FalloProveedor>(() => proveedor.EnviarAsync(conexion,
            new Secreto("privado"), new("modelo", "entrada", 10), default));
        Assert.True(error.RechazoConfirmado);
        Assert.Contains("Se requiere JSON", error.Detalle);
        Assert.DoesNotContain("privado", error.Detalle);
        Assert.DoesNotContain("invalid_request_error", error.ToString());
    }

    private static HttpResponseMessage Respuesta(string json)
    {
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }

    private static (IProveedorIa Proveedor, ConexionProveedor Conexion) Crear(string codigo, Handler handler)
    {
        var opciones = new EscenarioRouter().Opciones;
        opciones.Proveedores[codigo] = new ProveedorOptions
        {
            UrlBase = "https://example.invalid/",
            RutaGeneracion = "generar/{modelo}",
            RutaModelos = "modelos",
            VersionApi = "version-simulada"
        };
        var transporte = new TransporteProveedor(new Factory(handler), Options.Create(opciones));
        IProveedorIa proveedor = codigo switch
        {
            "OPENAI" => new OpenAiProveedor(transporte),
            "ANTHROPIC" => new AnthropicProveedor(transporte),
            "GEMINI" => new GeminiProveedor(transporte),
            _ => throw new InvalidOperationException()
        };
        var credencial = new CredencialRouter(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "env:PRUEBA");
        return (proveedor, new ConexionProveedor(codigo, "https://example.invalid/", credencial));
    }

    private sealed class Handler(Func<HttpRequestMessage, Task<HttpResponseMessage>> enviar) : HttpMessageHandler
    {
        public int Llamadas { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            return enviar(request);
        }
    }

    private sealed class Factory(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, false);
    }
}
