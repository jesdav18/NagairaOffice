using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Tareas.Application.Dtos;
using Nagaira.Office.Features.Tareas.Application.Services.Interfaces;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Tareas.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class TareaController(ITareaAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<TareaDto>> Crear(GuardarTareaDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TareaDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TareaDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<TareaDto>> Actualizar(
        Guid id,
        GuardarTareaDto solicitud,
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
