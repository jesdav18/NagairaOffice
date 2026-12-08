using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.EntornosEjecucion.Domain;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.EntornosEjecucion.Infrastructure;

[ApiController]
[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class EntornoEjecucionController(ConfiguracionAppService<EntornoEjecucion, EntornoEjecucionDatos> service) : ControllerBase
{
    [HttpGet("{oficina:guid}")]
    public Task<IReadOnlyList<EntornoEjecucion>> Listar(Guid oficina, CancellationToken ct)
    {
        return service.ListarAsync(oficina, ct);
    }

    [HttpPut("{oficina:guid}/{id:guid}")]
    public Task<EntornoEjecucion> Guardar(Guid oficina, Guid id, GuardarConfiguracion<EntornoEjecucionDatos> datos, CancellationToken ct)
    {
        return service.GuardarAsync(oficina, id, datos, ct);
    }
}
