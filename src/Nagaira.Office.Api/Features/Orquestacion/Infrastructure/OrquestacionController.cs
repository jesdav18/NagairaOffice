using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Features.Shared.Domain;
namespace Nagaira.Office.Features.Orquestacion.Infrastructure;
[ApiController]
[ResponseCache(NoStore=true, Location=ResponseCacheLocation.None)]
public sealed class OrquestacionController(IOrquestacionAppService service):ControllerBase
{
    private Guid Usuario => Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier),out var id)?id:throw new AccesoDenegadoException("Inicia sesion.");
    [HttpGet("{office:guid}")] public Task<object> Get(Guid office,CancellationToken ct)=>service.Configuracion(office,ct);
    [Microsoft.AspNetCore.Authorization.Authorize(Roles="ADMIN")]
    [HttpPut("{office:guid}/permisos/{agent:guid}")] public async Task<IActionResult> Permissions(Guid office,Guid agent,string[] codes,CancellationToken ct){await service.Permisos(office,agent,codes,ct);return NoContent();}
    [HttpPut("{office:guid}")] public async Task<IActionResult> Put(Guid office,ConfigurarOrquestacion data,CancellationToken ct){await service.Configurar(office,data,ct);return NoContent();}
    [HttpPost("{office:guid}/solicitudes")] public Task<object> Create(Guid office,CrearSolicitud data,CancellationToken ct)=>service.Crear(office,Usuario,data,ct);
    [HttpGet("{office:guid}/solicitudes")]
    public Task<object> List(Guid office, CancellationToken ct, [FromQuery] int? pagina = null)
    {
        return pagina.HasValue ? service.ListarPagina(office, Usuario, pagina.Value, ct)
            : service.Listar(office, Usuario, ct);
    }
    [HttpGet("{office:guid}/solicitudes/{id:guid}")] public Task<object> Detail(Guid office,Guid id,CancellationToken ct)=>service.Detalle(office,Usuario,id,ct);
    [HttpDelete("{office:guid}/solicitudes/{id:guid}")]
    public async Task<IActionResult> Delete(Guid office,Guid id,CancellationToken ct){await service.Controlar(office,Usuario,id,"eliminar",ct);return NoContent();}
    [HttpPost("{office:guid}/solicitudes/{id:guid}/{operation:regex(^(pausar|reanudar|cancelar|reactivar)$)}")]
    public async Task<IActionResult> Control(Guid office,Guid id,string operation,CancellationToken ct){await service.Controlar(office,Usuario,id,operation,ct);return NoContent();}
    [HttpPost("{office:guid}/aprobaciones/{id:guid}")]
    public async Task<IActionResult> Approve(Guid office,Guid id,ResolverAprobacion data,CancellationToken ct){await service.Aprobar(office,Usuario,id,data,ct);return NoContent();}
    [HttpPost("{office:guid}/solicitudes/{id:guid}/mensajes")]
    public Task<object> FollowUp(Guid office, Guid id, EnviarSeguimiento data, CancellationToken ct)
    {
        return service.EnviarSeguimiento(office, Usuario, id, data, ct);
    }

    [HttpPost("{office:guid}/conversaciones")] public Task<object> Direct(Guid office,EnviarDirecto data,CancellationToken ct)=>service.Directo(office,Usuario,data,ct);
}
