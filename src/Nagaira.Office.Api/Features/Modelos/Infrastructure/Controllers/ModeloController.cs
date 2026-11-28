using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Modelos.Application.Dtos;
using Nagaira.Office.Features.Modelos.Application.Services.Interfaces;
using Nagaira.Office.Features.Modelos.Domain.Entities;

namespace Nagaira.Office.Features.Modelos.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class ModeloController(IModeloAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ModeloDto>> Crear(GuardarModeloDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ModeloDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ModeloDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ModeloDto>> Actualizar(
        Guid id,
        GuardarModeloDto solicitud,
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
