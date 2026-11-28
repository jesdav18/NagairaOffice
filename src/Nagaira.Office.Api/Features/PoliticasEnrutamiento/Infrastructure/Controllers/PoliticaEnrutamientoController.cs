using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Dtos;
using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Services.Interfaces;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class PoliticaEnrutamientoController(IPoliticaEnrutamientoAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<PoliticaEnrutamientoDto>> Crear(GuardarPoliticaEnrutamientoDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<PoliticaEnrutamientoDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<PoliticaEnrutamientoDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<PoliticaEnrutamientoDto>> Actualizar(
        Guid id,
        GuardarPoliticaEnrutamientoDto solicitud,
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
