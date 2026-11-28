using Nagaira.Office.Features.ProveedorCredenciales.Application.Interfaces;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Services;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Services.Interfaces;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Repositories;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Services;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Services.Interfaces;
using Nagaira.Office.Features.ProveedorCredenciales.Infrastructure.Mappers;
using Nagaira.Office.Features.ProveedorCredenciales.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.ProveedorCredenciales.Infrastructure;

public sealed class ProveedorCredencialInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IProveedorCredencialAppService, ProveedorCredencialAppService>();
        services.AddScoped<IProveedorCredencialDomainService, ProveedorCredencialDomainService>();
        services.AddScoped<IProveedorCredencialRepository, ProveedorCredencialRepository>();
        services.AddSingleton<IProveedorCredencialMapper, ProveedorCredencialMapper>();
    }
}
