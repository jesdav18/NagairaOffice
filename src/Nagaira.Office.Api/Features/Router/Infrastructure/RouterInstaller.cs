using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Router.Infrastructure.Persistence;
using Nagaira.Office.Features.Router.Infrastructure.Providers;
using Nagaira.Office.Features.Router.Infrastructure.Security;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Router.Infrastructure;

public sealed class RouterInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<RouterOptions>().Bind(configuration.GetSection("Router"))
            .Validate(options => options.TimeoutSegundos > 0 && options.AuditoriaTimeoutSegundos > 0
                && options.EsperaReintentoMilisegundos >= 0 && options.MaxRespuestaBytes > 0
                && options.MaxPaginasCatalogo > 0 && !string.IsNullOrWhiteSpace(options.PrefijoSecretos)
                && !string.IsNullOrWhiteSpace(options.MonedaComparacion), "Configuraci\u00f3n del router incompleta.");
        services.AddHttpClient("RouterIa", client => client.Timeout = Timeout.InfiniteTimeSpan)
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { AllowAutoRedirect = false })
            .RemoveAllLoggers();
        services.AddScoped<IRouterAppService, RouterAppService>();
        services.AddScoped<IRouterRepository, RouterRepository>();
        services.AddScoped<CatalogoRepository>();
        services.AddScoped<EjecutorIntento>();
        services.AddSingleton<SeleccionModelo>();
        services.AddSingleton<IContadorTokens, ContadorTokens>();
        services.AddSingleton<IReintentosRouter, ReintentosRouter>();
        services.AddSingleton<IPlanificadorGeneracion, PlanificadorGeneracion>();
        services.AddSingleton<IAlmacenSecretos>(provider => (IAlmacenSecretos?)provider.GetService<Nagaira.Office.Features.OficinaUi.Infrastructure.AlmacenSecretosLocal>()
            ?? new AlmacenSecretosEntorno(provider.GetRequiredService<IOptions<RouterOptions>>()));
        services.AddSingleton<TransporteProveedor>();
        services.AddSingleton<IProveedorIa, OpenAiProveedor>();
        services.AddSingleton<IProveedorIa, AnthropicProveedor>();
        services.AddSingleton<IProveedorIa, GeminiProveedor>();
    }
}
