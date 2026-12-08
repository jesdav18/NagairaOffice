using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nagaira.Office.Tests.Integration;
using Nagaira.Office.Tests.Router;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class CapabilitiesApiTests
{
    private sealed class Factory(string connection) : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Office"] = connection,
                ["Orquestacion:Habilitada"] = "false"
            }));
            builder.ConfigureTestServices(services => services.AddAuthentication("Test")
                .AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { }));
        }
    }

    [OrchestrationPostgresFact]
    public async Task AdministradorConfiguraSinExponerSecretosYUsuarioNoAdminNoPuede()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        await using var factory = new Factory(scope.Connection);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-User", scope.User.ToString());
        var configUrl = $"/api/capacidades/configuracion/{scope.Office}";
        client.DefaultRequestHeaders.Add("X-Test-Role", "LECTOR");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync(configUrl)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync($"/api/herramientas/invocaciones/{scope.Office}/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/capacidades/integraciones/{scope.Office}/{Guid.NewGuid()}/descubrir", new { })).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Role");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/capacidades/integraciones/{scope.Office}/{Guid.NewGuid()}/descubrir", new { })).StatusCode);
        var herramientaPedido = new { ejecucionId = Guid.NewGuid(), accionId = Guid.NewGuid(), claveIdempotencia = "test", parametros = "{}", recursos = Array.Empty<object>() };
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PostAsJsonAsync($"/api/herramientas/invocaciones/{scope.Office}", herramientaPedido)).StatusCode);
        var credential = new
        {
            version = 0,
            nombre = "Cuenta externa",
            tipoCredencial = "TOKEN",
            referenciaEntorno = "env:TEST_EXTERNAL_TOKEN",
            destinoAutorizado = "{}",
            activo = true
        };
        var url = configUrl + "/credenciales/" + Guid.NewGuid();
        Assert.Equal(HttpStatusCode.Forbidden, (await client.PutAsJsonAsync(url, credential)).StatusCode);
        client.DefaultRequestHeaders.Add("X-Nagaira-Request", "1");
        var saved = await client.PutAsJsonAsync(url, credential);
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        var body = await client.GetStringAsync(configUrl);
        Assert.Contains("Cuenta externa", body);
        Assert.DoesNotContain("TEST_EXTERNAL_TOKEN", body);
        Assert.DoesNotContain("secretoReferencia", body);
        var duplicate = await client.PutAsJsonAsync(url, credential);
        Assert.False(duplicate.IsSuccessStatusCode);
        var connections = $"/api/capacidades/conexiones/{scope.Office}/" + Guid.NewGuid();
        var response = await client.PutAsJsonAsync(connections, new
        {
            revision = 0,
            activo = true,
            datos = new { codigo = "externa", nombre = "Externa", tipoAdaptador = "REST", configuracion = "{}" }
        });
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var list = await client.GetStringAsync($"/api/capacidades/conexiones/{scope.Office}");
        Assert.Contains("Externa", list);
        var connectionId = System.Text.Json.JsonDocument.Parse(list).RootElement[0].GetProperty("id").GetGuid();
        var configured = await client.PutAsJsonAsync(connections, new
        {
            revision = 1, activo = true, datos = new { codigo = "externa", nombre = "Externa", tipoAdaptador = "REST",
                configuracion = System.Text.Json.JsonSerializer.Serialize(ExternalIntegrationsTests.Config,
                    Nagaira.Office.Features.IntegracionesHerramientas.Domain.ConfiguracionExterna.Json) }
        });
        Assert.True(configured.IsSuccessStatusCode, await configured.Content.ReadAsStringAsync());
        var imported = await client.PostAsJsonAsync($"/api/capacidades/integraciones/{scope.Office}/{connectionId}/openapi", new
        {
            documento = "{\"openapi\":\"3.1.0\",\"paths\":{\"/catalogo\":{\"get\":{\"operationId\":\"listar\"}}}}"
        });
        Assert.True(imported.IsSuccessStatusCode, await imported.Content.ReadAsStringAsync());
        Assert.Contains("listar", await imported.Content.ReadAsStringAsync());
        var acciones = await client.GetStringAsync($"/api/capacidades/acciones/{scope.Office}");
        Assert.Equal("[]", acciones);
    }
}
