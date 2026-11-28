using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Services.Interfaces;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;

namespace Nagaira.Office.Features.ProveedorCredenciales.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class ProveedorCredencialController(IProveedorCredencialAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ProveedorCredencialDto>> Crear(GuardarProveedorCredencialDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProveedorCredencialDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProveedorCredencialDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProveedorCredencialDto>> Actualizar(
        Guid id,
        GuardarProveedorCredencialDto solicitud,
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
