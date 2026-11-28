using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Memorias.Application.Dtos;
using Nagaira.Office.Features.Memorias.Application.Services.Interfaces;
using Nagaira.Office.Features.Memorias.Domain.Entities;

namespace Nagaira.Office.Features.Memorias.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class MemoriaController(IMemoriaAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<MemoriaDto>> Crear(GuardarMemoriaDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MemoriaDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MemoriaDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<MemoriaDto>> Actualizar(
        Guid id,
        GuardarMemoriaDto solicitud,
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
