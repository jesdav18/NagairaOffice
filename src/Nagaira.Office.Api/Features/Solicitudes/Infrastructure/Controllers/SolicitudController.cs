using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Solicitudes.Application.Dtos;
using Nagaira.Office.Features.Solicitudes.Application.Services.Interfaces;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Solicitudes.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class SolicitudController(ISolicitudAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<SolicitudDto>> Crear(GuardarSolicitudDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<SolicitudDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SolicitudDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<SolicitudDto>> Actualizar(
        Guid id,
        GuardarSolicitudDto solicitud,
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
