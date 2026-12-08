using System.Security.Claims;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Authorization;
using Nagaira.Office.Features.Autenticacion.Application;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Autenticacion.Infrastructure;

public sealed class AutenticacionInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddScoped<ICredencialesRepository, CredencialesRepository>();
        services.AddSingleton<IPasswordUsuario, PasswordUsuario>();
        services.AddScoped<IAutenticacionAppService, AutenticacionAppService>();
        services.AddAuthorization();
        services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.Cookie.Name = "Nagaira.Session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SameSite = SameSiteMode.Strict;
            options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
            options.ExpireTimeSpan = TimeSpan.FromHours(configuration.GetValue<double>("Autenticacion:HorasSesion", 8));
            options.SlidingExpiration = false;
            options.Events.OnRedirectToLogin = context => { context.Response.StatusCode = 401; return Task.CompletedTask; };
            options.Events.OnRedirectToAccessDenied = context => { context.Response.StatusCode = 403; return Task.CompletedTask; };
            options.Events.OnValidatePrincipal = async context =>
            {
                var repo = context.HttpContext.RequestServices.GetRequiredService<ICredencialesRepository>();
                if (!Guid.TryParse(context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id)) { context.RejectPrincipal(); return; }
                var usuario = await repo.SesionAsync(id, context.HttpContext.RequestAborted);
                if (usuario is null || usuario.Sello != context.Principal?.FindFirstValue("sello") || usuario.Rol != context.Principal.FindFirstValue(ClaimTypes.Role))
                { context.RejectPrincipal(); await context.HttpContext.SignOutAsync(); }
            };
        });
        services.Configure<MvcOptions>(options => options.Conventions.Add(new AccesoApiConvention()));
        services.AddOptions<CookieAuthenticationOptions>(CookieAuthenticationDefaults.AuthenticationScheme)
            .Configure<IWebHostEnvironment>((options, environment) => options.Cookie.SecurePolicy = environment.IsDevelopment() ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always);
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = 429;
            options.AddPolicy("login", context => RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString() ?? "local", _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = configuration.GetValue<int>("Autenticacion:IntentosPorMinuto", 10), Window = TimeSpan.FromMinutes(1), QueueLimit = 0
            }));
        });
    }
}
public sealed class AccesoApiConvention : IApplicationModelConvention
{
    public void Apply(ApplicationModel application)
    {
        foreach (var controller in application.Controllers)
        {
            var policy = new AuthorizationPolicyBuilder().RequireAuthenticatedUser();
            if (controller.ControllerName is not ("Autenticacion" or "CatalogoGrafico" or "Apariencias" or "Ambiente" or "Orquestacion")) policy.RequireRole("ADMIN");
            controller.Filters.Add(new AuthorizeFilter(policy.Build()));
        }
    }
}
