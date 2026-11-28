using System.Net;
using System.Net.Http.Json;
using System.Linq.Expressions;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;
using Moq;
using Nagaira.Office.Features.OficinaUi.Application;
using Nagaira.Office.Features.OficinaUi.Infrastructure;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Application.Dtos;
using Nagaira.Office.Features.Proveedores.Application.Services.Interfaces;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Services.Interfaces;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Router.Infrastructure.Security;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Tests.Integration;

namespace Nagaira.Office.Tests.OficinaUi;

public sealed class OficinaUiTests
{
    [Fact]
    public async Task PantallaYConfiguracionSeSirvenDesdeLaApi()
    {
        await using var factory = new OfficeApiFactory();
        using var client = factory.CreateClient();
        var html = await client.GetStringAsync("/settings.html");
        Assert.Contains("office.js", html);
        Assert.Contains("office-select", html);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/office.js")).StatusCode);
        var configuration = await client.GetFromJsonAsync<ConfiguracionUiDto>("/api/oficina-ui/configuracion");
        Assert.Contains("OPENAI", configuration!.Proveedores);
        Assert.Contains("Router", configuration.Rutas.Keys);
    }

    [Fact]
    public async Task GuardaCifradoYRecuperaSinPermitirCruzarOficinas()
    {
        var directory = Path.Combine(Path.GetTempPath(), "nagaira-ui-" + Guid.NewGuid().ToString("N"));
        try
        {
            var protection = new EphemeralDataProtectionProvider();
            var entorno = new AlmacenSecretosEntorno(Options.Create(new RouterOptions { PrefijoSecretos = "TEST_" }));
            var almacen = new AlmacenSecretosLocal(protection, new UbicacionSecretos(directory), entorno);
            var oficina = Guid.NewGuid();
            var referencia = await almacen.GuardarAsync(oficina, new Secreto("clave-ficticia-de-prueba"), CancellationToken.None);
            var archivo = Assert.Single(Directory.GetFiles(directory, "*.encrypted", SearchOption.AllDirectories));
            Assert.DoesNotContain("clave-ficticia-de-prueba", await File.ReadAllTextAsync(archivo));
            var credencial = new CredencialRouter(Guid.NewGuid(), oficina, Guid.NewGuid(), referencia);
            Assert.Equal("clave-ficticia-de-prueba", (await almacen.ResolverAsync(credencial, oficina, CancellationToken.None)).Leer());
            await Assert.ThrowsAsync<FalloProveedor>(() => almacen.ResolverAsync(credencial, Guid.NewGuid(), CancellationToken.None));
            await Assert.ThrowsAsync<FalloProveedor>(() => almacen.ResolverAsync(credencial with { Referencia = "local:../../otro" }, oficina, CancellationToken.None));
            await File.WriteAllTextAsync(archivo, "dato-alterado");
            await Assert.ThrowsAsync<FalloProveedor>(() => almacen.ResolverAsync(credencial, oficina, CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }
    }

    [Fact]
    public async Task RegistroReutilizaProveedorYPersisteSoloReferencia()
    {
        var oficina = Guid.NewGuid();
        var proveedor = new ProveedorDto(Guid.NewGuid(), "OpenAI", "OPENAI", "https://example.invalid/", true, DateTimeOffset.UtcNow, null);
        var proveedores = new Mock<IProveedorAppService>(MockBehavior.Strict);
        proveedores.Setup(item => item.ListarAsync(It.IsAny<CancellationToken>())).ReturnsAsync([proveedor]);
        var credenciales = new Mock<IProveedorCredencialAppService>(MockBehavior.Strict);
        var referencia = "local:" + Guid.NewGuid().ToString("N");
        credenciales.Setup(item => item.CrearAsync(It.Is<GuardarProveedorCredencialDto>(datos => datos.OficinaId == oficina
            && datos.ProveedorId == proveedor.Id && datos.SecretoReferencia == referencia), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new ProveedorCredencialDto(Guid.NewGuid(), proveedor.Id, oficina, "Principal", referencia, true, DateTimeOffset.UtcNow, null));
        var integridad = new Mock<IIntegridadRepository>(MockBehavior.Strict);
        integridad.Setup(item => item.ExisteAsync(It.IsAny<Expression<Func<Oficina, bool>>>(), It.IsAny<CancellationToken>(), false)).ReturnsAsync(true);
        var secretos = new Mock<ISecretosEditables>(MockBehavior.Strict);
        secretos.Setup(item => item.GuardarAsync(oficina, It.Is<Secreto>(secreto => secreto.Leer() == "clave-ficticia"), It.IsAny<CancellationToken>())).ReturnsAsync(referencia);
        var options = new RouterOptions();
        options.Proveedores["OPENAI"] = new ProveedorOptions { UrlBase = proveedor.UrlBase };
        var servicio = new OficinaUiAppService(Mock.Of<IConfiguracionUi>(), proveedores.Object, credenciales.Object, integridad.Object, secretos.Object, Options.Create(options));
        var solicitud = new RegistrarConexionDto { OficinaId = oficina, Codigo = "OPENAI", Nombre = "Principal", ApiKey = "clave-ficticia" };
        var respuesta = await servicio.RegistrarAsync(solicitud, CancellationToken.None);
        Assert.Equal(referencia, respuesta.SecretoReferencia);
        Assert.Equal(string.Empty, solicitud.ApiKey);
        Assert.DoesNotContain("clave-ficticia", System.Text.Json.JsonSerializer.Serialize(respuesta));
        proveedores.Verify(item => item.CrearAsync(It.IsAny<GuardarProveedorDto>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}
