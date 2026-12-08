using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.StaticFiles;
using Nagaira.Office.Infrastructure.Configuration;

namespace Nagaira.Office.Infrastructure.Hosting;

public static class OfficePipelineExtensions
{
    public static IApplicationBuilder UseOfficePipeline(this IApplicationBuilder application)
    {
        var endpoints = application.ApplicationServices.GetRequiredService<IOptions<EndpointOptions>>().Value;
        application.UseExceptionHandler();
        application.UseDefaultFiles();
        var contentTypes = new FileExtensionContentTypeProvider();
        contentTypes.Mappings[".glb"] = "model/gltf-binary";
        contentTypes.Mappings[".hdr"] = "application/octet-stream";
        application.UseStaticFiles(new StaticFileOptions
        {
            ContentTypeProvider = contentTypes,
            OnPrepareResponse = RevalidateInterface
        });
        application.UseRouting();
        application.UseRateLimiter();
        application.UseAuthentication();
        application.UseAuthorization();
        application.UseEndpoints(routes =>
        {
            routes.MapControllers();
            routes.MapHealthChecks(endpoints.Liveness, new HealthCheckOptions
            {
                Predicate = _ => false
            });
            routes.MapHealthChecks(endpoints.Readiness);
        });
        return application;
    }
    private static void RevalidateInterface(StaticFileResponseContext context)
    {
        var extension = Path.GetExtension(context.File.Name);
        if (extension is ".html" or ".js" or ".css")
        {
            context.Context.Response.Headers.CacheControl = "no-cache";
        }
    }
}
