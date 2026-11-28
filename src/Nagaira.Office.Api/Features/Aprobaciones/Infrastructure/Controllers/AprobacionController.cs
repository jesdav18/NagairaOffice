using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Aprobaciones.Application.Dtos;
using Nagaira.Office.Features.Aprobaciones.Application.Services.Interfaces;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;

namespace Nagaira.Office.Features.Aprobaciones.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class AprobacionController(IAprobacionAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AprobacionDto>> Crear(GuardarAprobacionDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AprobacionDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AprobacionDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AprobacionDto>> Actualizar(
        Guid id,
        GuardarAprobacionDto solicitud,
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
