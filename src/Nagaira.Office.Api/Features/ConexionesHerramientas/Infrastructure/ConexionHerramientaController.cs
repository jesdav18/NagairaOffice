using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.ConexionesHerramientas.Infrastructure;

[ApiController]
[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ConexionHerramientaController(ConfiguracionAppService<ConexionHerramienta, ConexionHerramientaDatos> service) : ControllerBase
{
    [HttpGet("{oficina:guid}")]
    public Task<IReadOnlyList<ConexionHerramienta>> Listar(Guid oficina, CancellationToken ct)
    {
        return service.ListarAsync(oficina, ct);
    }

    [HttpPut("{oficina:guid}/{id:guid}")]
    public Task<ConexionHerramienta> Guardar(Guid oficina, Guid id, GuardarConfiguracion<ConexionHerramientaDatos> datos, CancellationToken ct)
    {
        return service.GuardarAsync(oficina, id, datos, ct);
    }
}
