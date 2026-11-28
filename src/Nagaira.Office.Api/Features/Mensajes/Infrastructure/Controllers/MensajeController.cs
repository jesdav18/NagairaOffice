using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Mensajes.Application.Dtos;
using Nagaira.Office.Features.Mensajes.Application.Services.Interfaces;
using Nagaira.Office.Features.Mensajes.Domain.Entities;

namespace Nagaira.Office.Features.Mensajes.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class MensajeController(IMensajeAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<MensajeDto>> Crear(GuardarMensajeDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<MensajeDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<MensajeDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<MensajeDto>> Actualizar(
        Guid id,
        GuardarMensajeDto solicitud,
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
