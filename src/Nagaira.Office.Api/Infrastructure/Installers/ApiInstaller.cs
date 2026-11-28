using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Nagaira.Office.Infrastructure.Configuration;
using Nagaira.Office.Infrastructure.Errors;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Infrastructure.Installers;

public sealed class ApiInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddLogging(logging =>
        {
            logging.ClearProviders();
            logging.AddConsole();
        });
        services.AddOptions<EndpointOptions>()
            .Bind(configuration.GetSection(EndpointOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();
        services.AddControllers()
            .AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow;
            });
        services.AddOptions<MvcOptions>()
            .Configure<IOptions<EndpointOptions>>((options, endpoints) =>
            {
                options.Conventions.Add(new OfficeRouteConvention(endpoints.Value));
            });
        services.AddSingleton(TimeProvider.System);
        services.AddProblemDetails();
        services.AddExceptionHandler<ApiExceptionHandler>();
    }
}
