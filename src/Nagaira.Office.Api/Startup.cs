using Nagaira.Office.Infrastructure.Hosting;
using Nagaira.WebApi.Utilities.Extensions;

namespace Nagaira.Office;

public sealed class Startup(IConfiguration configuration)
{
    public void ConfigureServices(IServiceCollection services)
    {
        services.InstallServices<Startup>(configuration);
    }

    public void Configure(IApplicationBuilder application)
    {
        application.UseOfficePipeline();
    }
}
