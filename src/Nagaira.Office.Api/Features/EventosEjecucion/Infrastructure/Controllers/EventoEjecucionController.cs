using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.EventosEjecucion.Application.Dtos;
using Nagaira.Office.Features.EventosEjecucion.Application.Services.Interfaces;
using Nagaira.Office.Features.EventosEjecucion.Domain.Entities;

namespace Nagaira.Office.Features.EventosEjecucion.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class EventoEjecucionController(IEventoEjecucionAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<EventoEjecucionDto>> Crear(GuardarEventoEjecucionDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<EventoEjecucionDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<EventoEjecucionDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<EventoEjecucionDto>> Actualizar(
        Guid id,
        GuardarEventoEjecucionDto solicitud,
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
