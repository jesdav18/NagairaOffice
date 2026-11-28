using Nagaira.Office.Features.OficinasUsuarios.Application.Interfaces;
using Nagaira.Office.Features.OficinasUsuarios.Application.Services;
using Nagaira.Office.Features.OficinasUsuarios.Application.Services.Interfaces;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Repositories;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Services;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Services.Interfaces;
using Nagaira.Office.Features.OficinasUsuarios.Infrastructure.Mappers;
using Nagaira.Office.Features.OficinasUsuarios.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.OficinasUsuarios.Infrastructure;

public sealed class OficinaUsuarioInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IOficinaUsuarioAppService, OficinaUsuarioAppService>();
        services.AddScoped<IOficinaUsuarioDomainService, OficinaUsuarioDomainService>();
        services.AddScoped<IOficinaUsuarioRepository, OficinaUsuarioRepository>();
        services.AddSingleton<IOficinaUsuarioMapper, OficinaUsuarioMapper>();
    }
}
