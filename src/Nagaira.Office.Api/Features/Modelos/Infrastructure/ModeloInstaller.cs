using Nagaira.Office.Features.Modelos.Application.Interfaces;
using Nagaira.Office.Features.Modelos.Application.Services;
using Nagaira.Office.Features.Modelos.Application.Services.Interfaces;
using Nagaira.Office.Features.Modelos.Domain.Repositories;
using Nagaira.Office.Features.Modelos.Domain.Services;
using Nagaira.Office.Features.Modelos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Modelos.Infrastructure.Mappers;
using Nagaira.Office.Features.Modelos.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Modelos.Infrastructure;

public sealed class ModeloInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IModeloAppService, ModeloAppService>();
        services.AddScoped<IModeloDomainService, ModeloDomainService>();
        services.AddScoped<IModeloRepository, ModeloRepository>();
        services.AddSingleton<IModeloMapper, ModeloMapper>();
        services.AddSingleton<IReglasRuntimeModelo, ReglasRuntimeModelo>();
    }
}
