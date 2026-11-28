using Nagaira.Office.Features.ModelosCapacidades.Application.Interfaces;
using Nagaira.Office.Features.ModelosCapacidades.Application.Services;
using Nagaira.Office.Features.ModelosCapacidades.Application.Services.Interfaces;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Repositories;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Services;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Services.Interfaces;
using Nagaira.Office.Features.ModelosCapacidades.Infrastructure.Mappers;
using Nagaira.Office.Features.ModelosCapacidades.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.ModelosCapacidades.Infrastructure;

public sealed class ModeloCapacidadInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IModeloCapacidadAppService, ModeloCapacidadAppService>();
        services.AddScoped<IModeloCapacidadDomainService, ModeloCapacidadDomainService>();
        services.AddScoped<IModeloCapacidadRepository, ModeloCapacidadRepository>();
        services.AddSingleton<IModeloCapacidadMapper, ModeloCapacidadMapper>();
    }
}
