using Nagaira.Office.Features.Tareas.Application.Interfaces;
using Nagaira.Office.Features.Tareas.Application.Services;
using Nagaira.Office.Features.Tareas.Application.Services.Interfaces;
using Nagaira.Office.Features.Tareas.Domain.Repositories;
using Nagaira.Office.Features.Tareas.Domain.Services;
using Nagaira.Office.Features.Tareas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Tareas.Infrastructure.Mappers;
using Nagaira.Office.Features.Tareas.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Tareas.Infrastructure;

public sealed class TareaInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ITareaAppService, TareaAppService>();
        services.AddScoped<ITareaDomainService, TareaDomainService>();
        services.AddScoped<ITareaRepository, TareaRepository>();
        services.AddSingleton<ITareaMapper, TareaMapper>();
    }
}
