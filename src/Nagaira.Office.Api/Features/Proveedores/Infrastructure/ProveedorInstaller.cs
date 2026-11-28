using Nagaira.Office.Features.Proveedores.Application.Interfaces;
using Nagaira.Office.Features.Proveedores.Application.Services;
using Nagaira.Office.Features.Proveedores.Application.Services.Interfaces;
using Nagaira.Office.Features.Proveedores.Domain.Repositories;
using Nagaira.Office.Features.Proveedores.Domain.Services;
using Nagaira.Office.Features.Proveedores.Domain.Services.Interfaces;
using Nagaira.Office.Features.Proveedores.Infrastructure.Mappers;
using Nagaira.Office.Features.Proveedores.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Proveedores.Infrastructure;

public sealed class ProveedorInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IProveedorAppService, ProveedorAppService>();
        services.AddScoped<IProveedorDomainService, ProveedorDomainService>();
        services.AddScoped<IProveedorRepository, ProveedorRepository>();
        services.AddSingleton<IProveedorMapper, ProveedorMapper>();
    }
}
