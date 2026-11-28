using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Permisos.Application.Dtos;
using Nagaira.Office.Features.Permisos.Application.Services.Interfaces;
using Nagaira.Office.Features.Permisos.Domain.Entities;

namespace Nagaira.Office.Features.Permisos.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class PermisoController(IPermisoAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<PermisoDto>> Crear(GuardarPermisoDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PermisoDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PermisoDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PermisoDto>> Actualizar(
        Guid id,
        GuardarPermisoDto solicitud,
        CancellationToken cancellationToken)
    {
        return Ok(await appService.ActualizarAsync(id, solicitud, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Eliminar(Guid id, CancellationToken cancellationToken)
    {
        await appService.EliminarAsync(id, cancellationToken);
        return NoContent();
    }
}
