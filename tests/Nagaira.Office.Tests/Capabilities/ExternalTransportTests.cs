using System.Net;
using System.Text;
using Moq;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class ExternalTransportTests
{
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    public async Task GitConservaEstadoHttpSinExponerCuerpo(HttpStatusCode estado)
    {
        var transport = new TransportePrueba(SinSecreto(), _ => new(estado)
        {
            Content = new StringContent("contenido externo sensible")
        });
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => transport.EnviarAsync(
            Peticion(), null, "application/x-git-upload-pack-request", null, default));
        Assert.Equal(estado, error.StatusCode);
        Assert.DoesNotContain("contenido externo sensible", error.Message);
    }

    [Fact]
    public async Task TransporteInyectaSecretoSoloEnCabeceraYRedactaEco()
    {
        var resolver = new Mock<ICredencialExterna>();
        resolver.Setup(x => x.ResolverAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>())).ReturnsAsync("secreto-prueba");
        var transport = new TransportePrueba(resolver.Object, request =>
        {
            Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
            Assert.Equal("secreto-prueba", request.Headers.Authorization.Parameter);
            Assert.DoesNotContain("secreto-prueba", request.RequestUri!.AbsoluteUri);
            return Response("{\"eco\":\"secreto-prueba\"}");
        });
        var result = await transport.EnviarAsync(Peticion() with
        {
            CredencialId = Guid.NewGuid(), Conexion = ExternalIntegrationsTests.Config with { Autenticacion = "BEARER" }
        }, default);
        Assert.DoesNotContain("secreto-prueba", result.Contenido);
        Assert.Contains("[REDACTADO]", result.Contenido);
    }

    [Fact]
    public async Task NoSigueRedireccionesNiAceptaResultadosEnormes()
    {
        var redirect = new TransportePrueba(SinSecreto(), _ => new(HttpStatusCode.Redirect));
        await Assert.ThrowsAsync<DomainValidationException>(() => redirect.EnviarAsync(Peticion(), default));
        var large = new TransportePrueba(SinSecreto(), _ => Response(new string('x', 100)));
        await Assert.ThrowsAsync<DomainValidationException>(() => large.EnviarAsync(Peticion() with { MaxBytes = 20 }, default));
    }

    [Fact]
    public async Task LeeSseHastaRespuestaCorrelacionadaYRechazaSolicitudesDelServidor()
    {
        var eventos = "event: message\ndata: {\"jsonrpc\":\"2.0\",\"method\":\"notifications/progress\"}\n\n"
            + "event: message\ndata: {\"jsonrpc\":\"2.0\",\"id\":\"wanted\",\"result\":{\"ok\":true}}\n\n";
        var transport = new TransportePrueba(SinSecreto(), _ => Response(eventos, "text/event-stream"));
        var result = await transport.EnviarAsync(Peticion() with { IdRespuesta = "wanted" }, default);
        Assert.Contains("wanted", result.Contenido);
        Assert.DoesNotContain("progress", result.Contenido);
        var malicious = new TransportePrueba(SinSecreto(), _ => Response("data: {\"jsonrpc\":\"2.0\",\"id\":\"other\",\"method\":\"sampling/createMessage\"}\n\n", "text/event-stream"));
        await Assert.ThrowsAsync<DomainValidationException>(() => malicious.EnviarAsync(Peticion() with { IdRespuesta = "wanted" }, default));
    }

    private static ICredencialExterna SinSecreto()
    {
        var mock = new Mock<ICredencialExterna>();
        mock.Setup(x => x.ResolverAsync(It.IsAny<PeticionExterna>(), It.IsAny<CancellationToken>())).ReturnsAsync((string?)null);
        return mock.Object;
    }

    private static PeticionExterna Peticion() => new(Guid.NewGuid(), null, ExternalIntegrationsTests.Config,
        new Uri(ExternalIntegrationsTests.Config.UrlBase), "POST", "{}", new Dictionary<string, string>(), 65536);

    private static HttpResponseMessage Response(string body, string tipo = "application/json")
        => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, tipo) };

    private sealed class TransportePrueba(ICredencialExterna secrets, Func<HttpRequestMessage, HttpResponseMessage> callback)
        : TransporteExterno(secrets)
    {
        protected override HttpMessageHandler CrearHandler() => new Handler(callback);
    }

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> callback) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(callback(request));
    }
}
