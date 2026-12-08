using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.RecursosTrabajo.Infrastructure;

[ApiController]
[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class RecursoTrabajoController(ConfiguracionAppService<RecursoTrabajo, RecursoTrabajoDatos> service) : ControllerBase
{
    [HttpGet("{oficina:guid}")]
    public Task<IReadOnlyList<RecursoTrabajo>> Listar(Guid oficina, CancellationToken ct)
    {
        return service.ListarAsync(oficina, ct);
    }

    [HttpPut("{oficina:guid}/{id:guid}")]
    public Task<RecursoTrabajo> Guardar(Guid oficina, Guid id, GuardarConfiguracion<RecursoTrabajoDatos> datos, CancellationToken ct)
    {
        return service.GuardarAsync(oficina, id, datos, ct);
    }
}
