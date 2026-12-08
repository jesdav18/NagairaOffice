using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moq;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Domain.Repositories;

namespace Nagaira.Office.Tests.Integration;

public sealed class OfficeApiFactory : WebApplicationFactory<Program>
{
    private readonly List<Oficina> _oficinas = [];

    public Mock<IOficinaRepository> Repository { get; } = new();

    public IConfiguration TestConfiguration { get; } = new ConfigurationBuilder()
        .AddJsonFile(Path.Combine(AppContext.BaseDirectory, "appsettings.Tests.json"))
        .Build();

    public OfficeApiFactory()
    {
        ConfigureRepository();
    }

    public string OfficePath => "/" + TestConfiguration["Endpoints:Oficinas"];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddConfiguration(TestConfiguration));
        builder.ConfigureTestServices(services =>
        {
            services.AddAuthentication("Test").AddScheme<Microsoft.AspNetCore.Authentication.AuthenticationSchemeOptions, TestAuthenticationHandler>("Test", _ => { });
            services.RemoveAll<IOficinaRepository>();
            services.AddSingleton(Repository.Object);
        });
    }

    private void ConfigureRepository()
    {
        Repository.Setup(repository => repository.AgregarAsync(It.IsAny<Oficina>(), It.IsAny<CancellationToken>()))
            .Callback<Oficina, CancellationToken>((oficina, _) => _oficinas.Add(oficina))
            .Returns(Task.CompletedTask);
        Repository.Setup(repository => repository.GuardarCambiosAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
        Repository.Setup(repository => repository.ObtenerActivaAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid id, CancellationToken _) => _oficinas.SingleOrDefault(oficina => oficina.Id == id && oficina.Activo));
        Repository.Setup(repository => repository.ListarActivasAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(() => (IReadOnlyList<Oficina>)_oficinas.Where(oficina => oficina.Activo).ToArray());
        Repository.Setup(repository => repository.ComprobarPersistenciaAsync(It.IsAny<CancellationToken>()))
            .Returns(Task.CompletedTask);
    }
}
