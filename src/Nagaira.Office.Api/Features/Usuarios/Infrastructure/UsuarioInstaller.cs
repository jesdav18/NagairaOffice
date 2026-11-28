using Nagaira.Office.Features.Usuarios.Application.Interfaces;
using Nagaira.Office.Features.Usuarios.Application.Services;
using Nagaira.Office.Features.Usuarios.Application.Services.Interfaces;
using Nagaira.Office.Features.Usuarios.Domain.Repositories;
using Nagaira.Office.Features.Usuarios.Domain.Services;
using Nagaira.Office.Features.Usuarios.Domain.Services.Interfaces;
using Nagaira.Office.Features.Usuarios.Infrastructure.Mappers;
using Nagaira.Office.Features.Usuarios.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.Usuarios.Infrastructure;

public sealed class UsuarioInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IUsuarioAppService, UsuarioAppService>();
        services.AddScoped<IUsuarioDomainService, UsuarioDomainService>();
        services.AddScoped<IUsuarioRepository, UsuarioRepository>();
        services.AddSingleton<IUsuarioMapper, UsuarioMapper>();
    }
}
