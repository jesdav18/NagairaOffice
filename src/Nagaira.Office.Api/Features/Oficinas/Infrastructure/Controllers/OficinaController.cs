using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Oficinas.Application.Dtos;
using Nagaira.Office.Features.Oficinas.Application.Services.Interfaces;

namespace Nagaira.Office.Features.Oficinas.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class OficinaController(IOficinaAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<OficinaDto>> Crear(
        GuardarOficinaDto solicitud,
        CancellationToken cancellationToken)
    {
        var oficina = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = oficina.Id }, oficina);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OficinaDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OficinaDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<OficinaDto>> Actualizar(
        Guid id,
        GuardarOficinaDto solicitud,
        CancellationToken cancellationToken)
    {
        return Ok(await appService.ActualizarAsync(id, solicitud, cancellationToken));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Desactivar(Guid id, CancellationToken cancellationToken)
    {
        await appService.DesactivarAsync(id, cancellationToken);
        return NoContent();
    }
}
