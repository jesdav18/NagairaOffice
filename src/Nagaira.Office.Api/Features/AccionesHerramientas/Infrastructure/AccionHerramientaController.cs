using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AccionesHerramientas.Infrastructure;

[ApiController]
[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AccionHerramientaController(ConfiguracionAppService<AccionHerramienta, AccionHerramientaDatos> service) : ControllerBase
{
    [HttpGet("{oficina:guid}")]
    public Task<IReadOnlyList<AccionHerramienta>> Listar(Guid oficina, CancellationToken ct)
    {
        return service.ListarAsync(oficina, ct);
    }

    [HttpPut("{oficina:guid}/{id:guid}")]
    public Task<AccionHerramienta> Guardar(Guid oficina, Guid id, GuardarConfiguracion<AccionHerramientaDatos> datos, CancellationToken ct)
    {
        return service.GuardarAsync(oficina, id, datos, ct);
    }
}
