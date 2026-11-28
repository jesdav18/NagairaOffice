using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Herramientas.Application.Dtos;
using Nagaira.Office.Features.Herramientas.Application.Services.Interfaces;
using Nagaira.Office.Features.Herramientas.Domain.Entities;

namespace Nagaira.Office.Features.Herramientas.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class HerramientaController(IHerramientaAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<HerramientaDto>> Crear(GuardarHerramientaDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<HerramientaDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<HerramientaDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<HerramientaDto>> Actualizar(
        Guid id,
        GuardarHerramientaDto solicitud,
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
