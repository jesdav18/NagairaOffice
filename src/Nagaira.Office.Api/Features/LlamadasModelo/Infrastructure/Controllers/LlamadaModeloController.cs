using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.LlamadasModelo.Application.Dtos;
using Nagaira.Office.Features.LlamadasModelo.Application.Services.Interfaces;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;

namespace Nagaira.Office.Features.LlamadasModelo.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class LlamadaModeloController(ILlamadaModeloAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<LlamadaModeloDto>> Crear(GuardarLlamadaModeloDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<LlamadaModeloDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<LlamadaModeloDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<LlamadaModeloDto>> Actualizar(
        Guid id,
        GuardarLlamadaModeloDto solicitud,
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
