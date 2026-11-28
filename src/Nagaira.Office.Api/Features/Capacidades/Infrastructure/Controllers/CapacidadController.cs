using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Capacidades.Application.Dtos;
using Nagaira.Office.Features.Capacidades.Application.Services.Interfaces;
using Nagaira.Office.Features.Capacidades.Domain.Entities;

namespace Nagaira.Office.Features.Capacidades.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class CapacidadController(ICapacidadAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<CapacidadDto>> Crear(GuardarCapacidadDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<CapacidadDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<CapacidadDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<CapacidadDto>> Actualizar(
        Guid id,
        GuardarCapacidadDto solicitud,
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
