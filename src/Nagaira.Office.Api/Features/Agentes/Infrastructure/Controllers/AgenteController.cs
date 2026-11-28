using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Agentes.Application.Dtos;
using Nagaira.Office.Features.Agentes.Application.Services.Interfaces;
using Nagaira.Office.Features.Agentes.Domain.Entities;

namespace Nagaira.Office.Features.Agentes.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class AgenteController(IAgenteAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AgenteDto>> Crear(GuardarAgenteDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<AgenteDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AgenteDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<AgenteDto>> Actualizar(
        Guid id,
        GuardarAgenteDto solicitud,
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
