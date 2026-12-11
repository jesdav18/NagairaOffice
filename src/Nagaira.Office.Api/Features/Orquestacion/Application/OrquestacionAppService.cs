using Nagaira.Office.Features.CatalogoGrafico.Application;

namespace Nagaira.Office.Features.Orquestacion.Application;

public sealed class OrquestacionAppService(
    IOrquestacionRepository repository,
    IAccesoCatalogo acceso) : IOrquestacionAppService
{
    public async Task<object> Configuracion(Guid oficina, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        return await repository.Configuracion(oficina, ct);
    }

    public async Task Permisos(Guid oficina, Guid agente, string[] codigos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        await repository.Permisos(oficina, agente, codigos, ct);
    }

    public async Task Configurar(Guid oficina, ConfigurarOrquestacion datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        await repository.Configurar(oficina, datos, ct);
    }

    public async Task<object> Crear(Guid oficina, Guid usuario, CrearSolicitud datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        return await repository.Crear(oficina, usuario, datos, ct);
    }

    public async Task<object> Directo(Guid oficina, Guid usuario, EnviarDirecto datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        return await repository.Directo(oficina, usuario, datos, ct);
    }

    public async Task<object> EnviarSeguimiento(Guid oficina, Guid usuario, Guid id,
        EnviarSeguimiento datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        return await repository.EnviarSeguimiento(oficina, usuario, id, datos, ct);
    }

    public async Task<object> Listar(Guid oficina, Guid usuario, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        return await repository.Listar(oficina, usuario, ct);
    }

    public async Task<object> ListarPagina(Guid oficina, Guid usuario, int pagina, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        return await repository.ListarPagina(oficina, usuario, pagina, ct);
    }

    public async Task<object> Detalle(Guid oficina, Guid usuario, Guid id, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        return await repository.Detalle(oficina, usuario, id, ct);
    }

    public async Task Controlar(Guid oficina, Guid usuario, Guid id, string accion, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        await repository.Controlar(oficina, usuario, id, accion, ct);
    }

    public async Task Aprobar(Guid oficina, Guid usuario, Guid id, ResolverAprobacion datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        await repository.Aprobar(oficina, usuario, id, datos, ct);
    }
}
