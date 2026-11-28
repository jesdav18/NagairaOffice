using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Router.Infrastructure;

namespace Nagaira.Office.Tests.Router;

public sealed class ProveedorRealFactAttribute : FactAttribute
{
    public ProveedorRealFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("NAGAIRA_ROUTER_LIVE") != "1")
        {
            Skip = "Integracion real desactivada. Requiere configuracion explicita y puede generar consumo facturable.";
        }
    }
}

public sealed class ProveedorRealTests
{
    [ProveedorRealFact]
    public async Task EjecutaProveedorConfiguradoExplicitamente()
    {
        var codigo = Requerir("NAGAIRA_ROUTER_LIVE_PROVEEDOR");
        var modelo = Requerir("NAGAIRA_ROUTER_LIVE_MODELO");
        var oficina = Guid.Parse(Requerir("NAGAIRA_ROUTER_LIVE_OFICINA"));
        var referencia = Requerir("NAGAIRA_ROUTER_LIVE_REFERENCIA");
        var limite = int.Parse(Requerir("NAGAIRA_ROUTER_LIVE_MAX_TOKENS"));
        var archivo = Requerir("NAGAIRA_ROUTER_LIVE_CONFIGURACION");
        var configuration = new ConfigurationBuilder().AddJsonFile(archivo).AddEnvironmentVariables().Build();
        var options = configuration.GetSection("Router").Get<RouterOptions>()!;
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        new RouterInstaller().InstallServices(servicios, configuration);
        await using var provider = servicios.BuildServiceProvider();
        var adapter = provider.GetServices<IProveedorIa>().Single(item => item.Codigo == codigo);
        var almacen = provider.GetRequiredService<IAlmacenSecretos>();
        var credencial = new CredencialRouter(Guid.NewGuid(), oficina, Guid.NewGuid(), referencia);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(options.TimeoutSegundos));
        var secreto = await almacen.ResolverAsync(credencial, oficina, timeout.Token);
        var conexion = new ConexionProveedor(codigo, options.Proveedores[codigo].UrlBase, credencial);
        var respuesta = await adapter.EnviarAsync(conexion, secreto, new PeticionProveedor(modelo, "Responde solamente OK.", limite), timeout.Token);
        Assert.True(respuesta.Completa);
        Assert.NotEmpty(respuesta.Texto);
    }

    private static string Requerir(string nombre)
    {
        return Environment.GetEnvironmentVariable(nombre)
            ?? throw new InvalidOperationException("Falta configuracion explicita de integracion real: " + nombre);
    }
}
