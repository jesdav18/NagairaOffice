using Nagaira.Office.Features.DependenciasTareas.Application.Interfaces;
using Nagaira.Office.Features.DependenciasTareas.Application.Services;
using Nagaira.Office.Features.DependenciasTareas.Application.Services.Interfaces;
using Nagaira.Office.Features.DependenciasTareas.Domain.Repositories;
using Nagaira.Office.Features.DependenciasTareas.Domain.Services;
using Nagaira.Office.Features.DependenciasTareas.Domain.Services.Interfaces;
using Nagaira.Office.Features.DependenciasTareas.Infrastructure.Mappers;
using Nagaira.Office.Features.DependenciasTareas.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.DependenciasTareas.Infrastructure;

public sealed class DependenciaTareaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IDependenciaTareaAppService, DependenciaTareaAppService>();
        services.AddScoped<IDependenciaTareaDomainService, DependenciaTareaDomainService>();
        services.AddScoped<IDependenciaTareaRepository, DependenciaTareaRepository>();
        services.AddSingleton<IDependenciaTareaMapper, DependenciaTareaMapper>();
    }
}
