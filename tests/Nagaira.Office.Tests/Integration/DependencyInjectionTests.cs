using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nagaira.Office.Features.Oficinas.Application.Services;
using Nagaira.Office.Features.Oficinas.Application.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Domain.Repositories;
using Nagaira.Office.Features.Oficinas.Domain.Services;
using Nagaira.Office.Features.Oficinas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Oficinas.Infrastructure.Persistence;
using Nagaira.Office.Infrastructure.Persistence;

namespace Nagaira.Office.Tests.Integration;

public sealed class DependencyInjectionTests
{
    [Fact]
    public void InstallersDescubrenLosServiciosRealesConAlcanceCorrecto()
    {
        using var factory = new OfficeApiFactory();
        var services = new ServiceCollection();
        services.AddLogging();
        new Startup(factory.TestConfiguration).ConfigureServices(services);
        using var provider = services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateScopes = true
        });
        using var firstScope = provider.CreateScope();
        using var secondScope = provider.CreateScope();
        var scope = firstScope.ServiceProvider;

        Assert.IsType<OficinaAppService>(scope.GetRequiredService<IOficinaAppService>());
        Assert.IsType<OficinaDomainService>(scope.GetRequiredService<IOficinaDomainService>());
        Assert.IsType<OficinaRepository>(scope.GetRequiredService<IOficinaRepository>());
        var context = scope.GetRequiredService<OfficeDbContext>();
        Assert.Equal("Npgsql.EntityFrameworkCore.PostgreSQL", context.Database.ProviderName);
        Assert.Same(context, scope.GetRequiredService<OfficeDbContext>());
        Assert.NotSame(context, secondScope.ServiceProvider.GetRequiredService<OfficeDbContext>());
    }

    [Fact]
    public void ConexionAusenteImpideIniciar()
    {
        var configuration = new ConfigurationBuilder().Build();
        var exception = Assert.Throws<InvalidOperationException>(() =>
            new Startup(configuration).ConfigureServices(new ServiceCollection()));

        Assert.Contains("ConnectionStrings__Office", exception.Message);
    }
}
