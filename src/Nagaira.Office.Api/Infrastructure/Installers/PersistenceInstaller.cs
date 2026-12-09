using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;
using Npgsql;

namespace Nagaira.Office.Infrastructure.Installers;

public sealed class PersistenceInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Office");
        ValidateConnectionString(connectionString);
        services.AddDbContext<OfficeDbContext>(options => options.UseNpgsql(connectionString));
        services.AddDataProtection();
        services.AddSingleton(provider => new RegistroRecuperacion(
            Path.Combine(provider.GetRequiredService<IHostEnvironment>().ContentRootPath, "App_Data", "recuperacion"),
            provider.GetRequiredService<Microsoft.AspNetCore.DataProtection.IDataProtectionProvider>(),
            provider.GetRequiredService<ILogger<RegistroRecuperacion>>()));
        services.AddScoped<RecuperacionPersistencia>();
    }

    private static void ValidateConnectionString(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Configure ConnectionStrings__Office antes de iniciar la API.");
        }

        var settings = new NpgsqlConnectionStringBuilder(connectionString);

        if (string.IsNullOrWhiteSpace(settings.Host) || string.IsNullOrWhiteSpace(settings.Database))
        {
            throw new InvalidOperationException("La conexión Office requiere Host y Database explícitos.");
        }
    }
}
