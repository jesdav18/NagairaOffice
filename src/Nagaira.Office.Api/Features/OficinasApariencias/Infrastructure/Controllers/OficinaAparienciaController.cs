using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.OficinasApariencias.Application.Dtos;
using Nagaira.Office.Features.OficinasApariencias.Application.Services.Interfaces;
using Nagaira.Office.Features.OficinasApariencias.Domain.Entities;

namespace Nagaira.Office.Features.OficinasApariencias.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class OficinaAparienciaController(IOficinaAparienciaAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<OficinaAparienciaDto>> Crear(GuardarOficinaAparienciaDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<OficinaAparienciaDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OficinaAparienciaDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<OficinaAparienciaDto>> Actualizar(
        Guid id,
        GuardarOficinaAparienciaDto solicitud,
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
