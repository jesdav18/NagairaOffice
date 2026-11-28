using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Proveedores.Application.Dtos;
using Nagaira.Office.Features.Proveedores.Application.Services.Interfaces;
using Nagaira.Office.Features.Proveedores.Domain.Entities;

namespace Nagaira.Office.Features.Proveedores.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class ProveedorController(IProveedorAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ProveedorDto>> Crear(GuardarProveedorDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProveedorDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProveedorDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProveedorDto>> Actualizar(
        Guid id,
        GuardarProveedorDto solicitud,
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
