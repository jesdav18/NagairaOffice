using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Conversaciones.Application.Dtos;
using Nagaira.Office.Features.Conversaciones.Application.Services.Interfaces;
using Nagaira.Office.Features.Conversaciones.Domain.Entities;

namespace Nagaira.Office.Features.Conversaciones.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class ConversacionController(IConversacionAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ConversacionDto>> Crear(GuardarConversacionDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ConversacionDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ConversacionDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ConversacionDto>> Actualizar(
        Guid id,
        GuardarConversacionDto solicitud,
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
