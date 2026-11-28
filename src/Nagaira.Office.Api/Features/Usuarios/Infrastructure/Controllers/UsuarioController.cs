using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Usuarios.Application.Dtos;
using Nagaira.Office.Features.Usuarios.Application.Services.Interfaces;
using Nagaira.Office.Features.Usuarios.Domain.Entities;

namespace Nagaira.Office.Features.Usuarios.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class UsuarioController(IUsuarioAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<UsuarioDto>> Crear(GuardarUsuarioDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { id = entidad.Id }, entidad);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UsuarioDto>> Obtener(Guid id, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(id, cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<UsuarioDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<UsuarioDto>> Actualizar(
        Guid id,
        GuardarUsuarioDto solicitud,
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
