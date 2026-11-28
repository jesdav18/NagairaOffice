using Nagaira.Office.Features.Herramientas.Application.Interfaces;
using Nagaira.Office.Features.Herramientas.Application.Services;
using Nagaira.Office.Features.Herramientas.Application.Services.Interfaces;
using Nagaira.Office.Features.Herramientas.Domain.Repositories;
using Nagaira.Office.Features.Herramientas.Domain.Services;
using Nagaira.Office.Features.Herramientas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Herramientas.Infrastructure.Mappers;
using Nagaira.Office.Features.Herramientas.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Herramientas.Infrastructure;

public sealed class HerramientaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IHerramientaAppService, HerramientaAppService>();
        services.AddScoped<IHerramientaDomainService, HerramientaDomainService>();
        services.AddScoped<IHerramientaRepository, HerramientaRepository>();
        services.AddSingleton<IHerramientaMapper, HerramientaMapper>();
    }
}
