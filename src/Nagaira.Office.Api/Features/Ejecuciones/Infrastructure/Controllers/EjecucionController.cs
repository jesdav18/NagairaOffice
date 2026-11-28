using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Ejecuciones.Application.Dtos;
using Nagaira.Office.Features.Ejecuciones.Application.Services.Interfaces;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;

namespace Nagaira.Office.Features.Ejecuciones.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class EjecucionController(IEjecucionAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<EjecucionDto>> Crear(GuardarEjecucionDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EjecucionDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EjecucionDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<EjecucionDto>> Actualizar(
        Guid id,
        GuardarEjecucionDto solicitud,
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
