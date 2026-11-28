using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.AgentesPermisos.Application.Dtos;
using Nagaira.Office.Features.AgentesPermisos.Application.Services.Interfaces;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

namespace Nagaira.Office.Features.AgentesPermisos.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class AgentePermisoController(IAgentePermisoAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AgentePermisoDto>> Crear(GuardarAgentePermisoDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { agenteId = entidad.AgenteId, permisoId = entidad.PermisoId }, entidad);
    }

    [HttpGet("{agenteId:guid}/{permisoId:guid}")]
    public async Task<ActionResult<AgentePermisoDto>> Obtener(Guid agenteId, Guid permisoId, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(new AgentePermisoClave(agenteId, permisoId), cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AgentePermisoDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{agenteId:guid}/{permisoId:guid}")]
    public async Task<ActionResult<AgentePermisoDto>> Actualizar(
        Guid agenteId, Guid permisoId,
        GuardarAgentePermisoDto solicitud,
        CancellationToken cancellationToken)
    {
        return Ok(await appService.ActualizarAsync(new AgentePermisoClave(agenteId, permisoId), solicitud, cancellationToken));
    }

    [HttpDelete("{agenteId:guid}/{permisoId:guid}")]
    public async Task<IActionResult> Eliminar(Guid agenteId, Guid permisoId, CancellationToken cancellationToken)
    {
        await appService.EliminarAsync(new AgentePermisoClave(agenteId, permisoId), cancellationToken);
        return NoContent();
    }
}
