using System.Security.Claims;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.WebApi.Utilities.Configurations;

namespace Nagaira.Office.Features.CatalogoGrafico.Infrastructure;

public sealed class CatalogoGraficoInstaller : IInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CatalogoOptions>().Bind(configuration.GetSection("CatalogoGrafico"))
            .Validate(o => o.MaxArchivoBytes > 0 && o.MaxArchivoBytes < int.MaxValue - 1048576 && o.TamanoPagina > 0 && o.MaxTriangulos > 0 && o.MaxNodos > 0 && o.MaxTexturaLado > 0 && o.MaxPixelesTotales > 0 && o.MaxValoresAccesores > 0 && o.MaxDimensionMetros > 0, "Limites graficos invalidos.").ValidateOnStart();
        services.AddOptions<FormOptions>().Configure<IOptions<CatalogoOptions>>((o, c) => o.MultipartBodyLengthLimit = c.Value.MaxArchivoBytes + 1048576L);
        services.AddOptions<KestrelServerOptions>().Configure<IOptions<CatalogoOptions>>((o, c) => o.Limits.MaxRequestBodySize = c.Value.MaxArchivoBytes + 1048576L);
        services.AddScoped<ICatalogoRepository, CatalogoRepository>();
        services.AddScoped<IAccesoCatalogo, AccesoCatalogo>();
        services.AddScoped<ICatalogoAppService, CatalogoAppService>();
        services.AddScoped<IContextoCatalogo, ContextoCatalogo>();
        services.AddSingleton<IValidadorGrafico, ValidadorGrafico>();
        services.AddSingleton<IAlmacenGrafico, AlmacenGrafico>();
        services.AddSingleton<IVariantesGraficas, VariantesGraficas>();
    }
}
public sealed class ContextoCatalogo(OfficeDbContext db, IHttpContextAccessor accessor, IOptions<CatalogoOptions> options) : IContextoCatalogo
{
    public async Task<ConfiguracionCatalogoDto> ObtenerAsync(CancellationToken ct)
    {
        var user = accessor.HttpContext!.User;
        var admin = user.IsInRole("ADMIN");
        var id = Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var oficinas = await db.Oficinas.Where(o => o.Activo && (admin || db.Set<OficinaUsuario>().Any(m => m.OficinaId == o.Id && m.UsuarioId == id && m.Activo)))
            .OrderBy(o => o.Nombre).Select(o => new OficinaCatalogoDto(o.Id, o.Nombre, admin || db.Set<OficinaUsuario>().Any(m => m.OficinaId == o.Id && m.UsuarioId == id && m.Activo && options.Value.RolesEdicion.Contains(m.Rol)))).ToArrayAsync(ct);
        return new(options.Value.MaxArchivoBytes, options.Value.TamanoPagina, admin, oficinas, options.Value.ExtensionesGlb);
    }
}
