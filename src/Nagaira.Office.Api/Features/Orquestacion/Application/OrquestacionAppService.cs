using Nagaira.Office.Features.CatalogoGrafico.Application;
namespace Nagaira.Office.Features.Orquestacion.Application;
public sealed class OrquestacionAppService(IOrquestacionRepository repository, IAccesoCatalogo acceso)
{
    public async Task<object> Configuracion(Guid office,CancellationToken ct) { await acceso.ExigirAsync(office,false,ct);return await repository.Configuracion(office,ct); }
    public async Task Permisos(Guid office,Guid agent,string[] codes,CancellationToken ct) { await acceso.ExigirAsync(office,true,ct);await repository.Permisos(office,agent,codes,ct); }
    public async Task Configurar(Guid office,ConfigurarOrquestacion data,CancellationToken ct) { await acceso.ExigirAsync(office,true,ct);await repository.Configurar(office,data,ct); }
    public async Task<object> Crear(Guid office,Guid user,CrearSolicitud data,CancellationToken ct) { await acceso.ExigirAsync(office,true,ct);return await repository.Crear(office,user,data,ct); }
    public async Task<object> Directo(Guid office,Guid user,EnviarDirecto data,CancellationToken ct) { await acceso.ExigirAsync(office,true,ct);return await repository.Directo(office,user,data,ct); }
    public async Task<object> Listar(Guid office,Guid user,CancellationToken ct) { await acceso.ExigirAsync(office,false,ct);return await repository.Listar(office,user,ct); }
    public async Task<object> Detalle(Guid office,Guid user,Guid id,CancellationToken ct) { await acceso.ExigirAsync(office,false,ct);return await repository.Detalle(office,user,id,ct); }
    public async Task Controlar(Guid office,Guid user,Guid id,string action,CancellationToken ct) { await acceso.ExigirAsync(office,true,ct);await repository.Controlar(office,user,id,action,ct); }
    public async Task Aprobar(Guid office,Guid user,Guid id,ResolverAprobacion data,CancellationToken ct) { await acceso.ExigirAsync(office,true,ct);await repository.Aprobar(office,user,id,data,ct); }
}
