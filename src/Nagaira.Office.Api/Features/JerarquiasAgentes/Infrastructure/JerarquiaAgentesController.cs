using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.JerarquiasAgentes.Application;
using Nagaira.Office.Features.JerarquiasAgentes.Domain;

namespace Nagaira.Office.Features.JerarquiasAgentes.Infrastructure;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class JerarquiaAgentesController(IJerarquiaAgentesAppService service) : ControllerBase
{
    [HttpGet("{oficina:guid}")]
    public Task<IReadOnlyList<SupervisionAgente>> Listar(Guid oficina, CancellationToken ct)
    {
        return service.ListarAsync(oficina, ct);
    }

    [HttpPut("{oficina:guid}/{agente:guid}")]
    public Task<SupervisionAgente> Cambiar(Guid oficina, Guid agente,
        CambiarSupervisor cambio, CancellationToken ct)
    {
        return service.CambiarAsync(oficina, agente, cambio, ct);
    }
}
