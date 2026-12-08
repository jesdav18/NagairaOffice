using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.CapacidadesConfiguracion.Application;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

namespace Nagaira.Office.Features.CapacidadesConfiguracion.Infrastructure;

[ApiController]
[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CapacidadesConfiguracionController(CapacidadesConfiguracionAppService service, AccesoRepositorioAppService repositorios) : ControllerBase
{
    [HttpPost("{oficina:guid}/repositorios/probar")]
    public Task<ResultadoAccesoRepositorio> ProbarRepositorio(Guid oficina, ProbarAccesoRepositorio datos, CancellationToken ct)
    {
        return repositorios.ProbarAsync(oficina, datos, ct);
    }

    [HttpGet("{oficina:guid}")]
    public Task<object> Listar(Guid oficina, CancellationToken ct)
    {
        return service.ListarAsync(oficina, ct);
    }

    [HttpPut("{oficina:guid}/herramientas/{id:guid}")]
    public Task<Herramienta> Herramienta(Guid oficina, Guid id, GuardarHerramientaConfiguracion datos, CancellationToken ct)
    {
        return service.HerramientaAsync(oficina, id, datos, ct);
    }

    [HttpPut("{oficina:guid}/credenciales/{id:guid}")]
    public Task<object> Credencial(Guid oficina, Guid id, GuardarCredencialConfiguracion datos, CancellationToken ct)
    {
        return service.CredencialAsync(oficina, id, datos, ct);
    }

    [HttpPut("{oficina:guid}/permisos/{id:guid}")]
    public Task<AgentePermiso> Permiso(Guid oficina, Guid id, GuardarPermisoConfiguracion datos, CancellationToken ct)
    {
        return service.PermisoAsync(oficina, id, datos, ct);
    }

    [HttpPut("{oficina:guid}/asignaciones")]
    public async Task<IActionResult> Asignar(Guid oficina, GuardarAsignacion datos, CancellationToken ct)
    {
        await service.AsignarAsync(oficina, datos, ct);
        return NoContent();
    }
}
