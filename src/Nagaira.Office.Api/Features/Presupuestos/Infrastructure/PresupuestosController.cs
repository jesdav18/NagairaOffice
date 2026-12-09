using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Presupuestos.Application;
using Nagaira.Office.Features.Presupuestos.Domain;

namespace Nagaira.Office.Features.Presupuestos.Infrastructure;

[ApiController]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PresupuestosController(IPresupuestosAppService service) : ControllerBase
{
    [HttpGet("{oficina:guid}")]
    public Task<IReadOnlyList<PoliticaPresupuesto>> Listar(Guid oficina, CancellationToken ct)
    {
        return service.ListarAsync(oficina, ct);
    }

    [HttpPut("{oficina:guid}/{clave:guid}")]
    public Task<PoliticaPresupuesto> Configurar(Guid oficina, Guid clave,
        ConfigurarPresupuesto datos, CancellationToken ct)
    {
        return service.ConfigurarAsync(oficina, clave, datos, ct);
    }
}
