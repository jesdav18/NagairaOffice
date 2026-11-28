using Microsoft.AspNetCore.DataProtection;
using Nagaira.Office.Features.OficinaUi.Application;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Router.Infrastructure.Security;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.OficinaUi.Infrastructure;

public sealed class OficinaUiInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        var directorio = configuration["OficinaUi:DirectorioSecretos"];
        if (string.IsNullOrWhiteSpace(directorio))
        {
            directorio = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Nagaira.Office", "Secrets");
        }
        services.AddSingleton(new UbicacionSecretos(directorio));
        var proteccion = services.AddDataProtection().SetApplicationName("Nagaira.Office");
        if (OperatingSystem.IsWindows())
        {
            proteccion.PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(directorio, "keys"))).ProtectKeysWithDpapi();
        }
        services.AddSingleton<AlmacenSecretosEntorno>();
        services.AddSingleton<AlmacenSecretosLocal>();
        services.AddSingleton<ISecretosEditables>(provider => provider.GetRequiredService<AlmacenSecretosLocal>());
        services.AddSingleton<IConfiguracionUi, ConfiguracionUi>();
        services.AddScoped<IOficinaUiAppService, OficinaUiAppService>();
    }
}
