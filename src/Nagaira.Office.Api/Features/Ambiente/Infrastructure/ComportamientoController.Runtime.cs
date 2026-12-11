using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Ambiente.Application;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

public sealed partial class ComportamientoController
{
    [HttpGet("{oficina:guid}/runtime")]
    public Task<AdministracionRuntimeAmbientalDto> LeerRuntime(Guid oficina, CancellationToken ct)
    {
        return runtime.LeerOficinaAsync(oficina, ct);
    }

    [HttpPut("{oficina:guid}/runtime")]
    public async Task<IActionResult> GuardarRuntime(Guid oficina, GuardarRuntimeOficinaDto datos, CancellationToken ct)
    {
        await runtime.GuardarOficinaAsync(oficina, datos, ct);
        return NoContent();
    }

    [Authorize(Roles = "ADMIN")]
    [HttpGet("runtime/global")]
    public Task<ConfiguracionGlobalAmbientalDto> LeerRuntimeGlobal(CancellationToken ct)
    {
        return runtime.LeerGlobalAsync(ct);
    }

    [Authorize(Roles = "ADMIN")]
    [HttpPut("runtime/global")]
    public async Task<IActionResult> GuardarRuntimeGlobal(GuardarRuntimeGlobalDto datos, CancellationToken ct)
    {
        await runtime.GuardarGlobalAsync(datos, ct);
        return NoContent();
    }
}
