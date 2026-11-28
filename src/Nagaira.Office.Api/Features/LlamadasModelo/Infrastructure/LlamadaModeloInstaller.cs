using Nagaira.Office.Features.LlamadasModelo.Application.Interfaces;
using Nagaira.Office.Features.LlamadasModelo.Application.Services;
using Nagaira.Office.Features.LlamadasModelo.Application.Services.Interfaces;
using Nagaira.Office.Features.LlamadasModelo.Domain.Repositories;
using Nagaira.Office.Features.LlamadasModelo.Domain.Services;
using Nagaira.Office.Features.LlamadasModelo.Domain.Services.Interfaces;
using Nagaira.Office.Features.LlamadasModelo.Infrastructure.Mappers;
using Nagaira.Office.Features.LlamadasModelo.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.LlamadasModelo.Infrastructure;

public sealed class LlamadaModeloInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<ILlamadaModeloAppService, LlamadaModeloAppService>();
        services.AddScoped<ILlamadaModeloDomainService, LlamadaModeloDomainService>();
        services.AddScoped<ILlamadaModeloRepository, LlamadaModeloRepository>();
        services.AddSingleton<ILlamadaModeloMapper, LlamadaModeloMapper>();
    }
}
