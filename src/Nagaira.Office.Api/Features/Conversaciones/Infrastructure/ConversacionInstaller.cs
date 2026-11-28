using Nagaira.Office.Features.Conversaciones.Application.Interfaces;
using Nagaira.Office.Features.Conversaciones.Application.Services;
using Nagaira.Office.Features.Conversaciones.Application.Services.Interfaces;
using Nagaira.Office.Features.Conversaciones.Domain.Repositories;
using Nagaira.Office.Features.Conversaciones.Domain.Services;
using Nagaira.Office.Features.Conversaciones.Domain.Services.Interfaces;
using Nagaira.Office.Features.Conversaciones.Infrastructure.Mappers;
using Nagaira.Office.Features.Conversaciones.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Conversaciones.Infrastructure;

public sealed class ConversacionInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IConversacionAppService, ConversacionAppService>();
        services.AddScoped<IConversacionDomainService, ConversacionDomainService>();
        services.AddScoped<IConversacionRepository, ConversacionRepository>();
        services.AddSingleton<IConversacionMapper, ConversacionMapper>();
    }
}
