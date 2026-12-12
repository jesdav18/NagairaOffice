using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public sealed class ConfiguracionRuntimeAmbientalService(
    IConfiguracionRuntimeAmbientalRepository repository,
    IAccesoCatalogo acceso,
    IContextoCatalogo contexto, IAnfitrionAmbiental anfitrion) : IConfiguracionRuntimeAmbientalService
{
    public async Task<AdministracionRuntimeAmbientalDto> LeerOficinaAsync(Guid oficina, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        var permisos = await contexto.ObtenerAsync(ct);
        var disponible = await repository.EsquemaDisponibleAsync(ct);
        var puedeEditar = permisos.Administrador || permisos.Oficinas.Any(o => o.Id == oficina && o.PuedeEditar);
        return new(disponible, permisos.Administrador, puedeEditar,
            disponible ? await repository.LeerOficinaAsync(oficina, ct) : null, anfitrion.Habilitado, anfitrion.Preparado);
    }

    public async Task<ConfiguracionGlobalAmbientalDto> LeerGlobalAsync(CancellationToken ct)
    {
        await ExigirAdministradorAsync(false, ct);
        await ExigirEsquemaAsync(ct);
        return await repository.LeerGlobalAsync(ct);
    }

    public async Task GuardarOficinaAsync(Guid oficina, GuardarRuntimeOficinaDto datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        await ExigirEsquemaAsync(ct);
        datos.Configuracion?.Validar();
        await repository.GuardarOficinaAsync(oficina, datos, ct);
    }

    public async Task GuardarGlobalAsync(GuardarRuntimeGlobalDto datos, CancellationToken ct)
    {
        await ExigirAdministradorAsync(true, ct);
        await ExigirEsquemaAsync(ct);
        datos.Plantilla?.Validar();
        datos.Anfitrion?.Validar();
        await repository.GuardarGlobalAsync(datos, ct);
    }

    private async Task ExigirAdministradorAsync(bool escritura, CancellationToken ct)
    {
        await acceso.ExigirAsync(null, escritura, ct);
        if (!(await contexto.ObtenerAsync(ct)).Administrador)
        {
            throw new AccesoDenegadoException("La configuracion del anfitrion requiere administracion global.");
        }
    }

    private async Task ExigirEsquemaAsync(CancellationToken ct)
    {
        if (!await repository.EsquemaDisponibleAsync(ct))
        {
            throw new DomainConflictException("La preparacion del runtime ambiental requiere la migracion V028. El motor actual permanece operativo.");
        }
    }
}
