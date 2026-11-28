using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Artefactos.Application.Dtos;
using Nagaira.Office.Features.Artefactos.Application.Services.Interfaces;
using Nagaira.Office.Features.Artefactos.Domain.Entities;

namespace Nagaira.Office.Features.Artefactos.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class ArtefactoController(IArtefactoAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ArtefactoDto>> Crear(GuardarArtefactoDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ArtefactoDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ArtefactoDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ArtefactoDto>> Actualizar(
        Guid id,
        GuardarArtefactoDto solicitud,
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
