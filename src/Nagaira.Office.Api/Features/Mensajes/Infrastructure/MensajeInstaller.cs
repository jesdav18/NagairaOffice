using Nagaira.Office.Features.Mensajes.Application.Interfaces;
using Nagaira.Office.Features.Mensajes.Application.Services;
using Nagaira.Office.Features.Mensajes.Application.Services.Interfaces;
using Nagaira.Office.Features.Mensajes.Domain.Repositories;
using Nagaira.Office.Features.Mensajes.Domain.Services;
using Nagaira.Office.Features.Mensajes.Domain.Services.Interfaces;
using Nagaira.Office.Features.Mensajes.Infrastructure.Mappers;
using Nagaira.Office.Features.Mensajes.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Mensajes.Infrastructure;

public sealed class MensajeInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IMensajeAppService, MensajeAppService>();
        services.AddScoped<IMensajeDomainService, MensajeDomainService>();
        services.AddScoped<IMensajeRepository, MensajeRepository>();
        services.AddSingleton<IMensajeMapper, MensajeMapper>();
    }
}
