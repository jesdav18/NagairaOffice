using Nagaira.Office.Features.EventosEjecucion.Application.Interfaces;
using Nagaira.Office.Features.EventosEjecucion.Application.Services;
using Nagaira.Office.Features.EventosEjecucion.Application.Services.Interfaces;
using Nagaira.Office.Features.EventosEjecucion.Domain.Repositories;
using Nagaira.Office.Features.EventosEjecucion.Domain.Services;
using Nagaira.Office.Features.EventosEjecucion.Domain.Services.Interfaces;
using Nagaira.Office.Features.EventosEjecucion.Infrastructure.Mappers;
using Nagaira.Office.Features.EventosEjecucion.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.EventosEjecucion.Infrastructure;

public sealed class EventoEjecucionInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IEventoEjecucionAppService, EventoEjecucionAppService>();
        services.AddScoped<IEventoEjecucionDomainService, EventoEjecucionDomainService>();
        services.AddScoped<IEventoEjecucionRepository, EventoEjecucionRepository>();
        services.AddSingleton<IEventoEjecucionMapper, EventoEjecucionMapper>();
    }
}
