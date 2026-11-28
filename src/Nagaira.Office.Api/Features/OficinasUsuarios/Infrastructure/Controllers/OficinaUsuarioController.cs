using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.OficinasUsuarios.Application.Dtos;
using Nagaira.Office.Features.OficinasUsuarios.Application.Services.Interfaces;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;

namespace Nagaira.Office.Features.OficinasUsuarios.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class OficinaUsuarioController(IOficinaUsuarioAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<OficinaUsuarioDto>> Crear(GuardarOficinaUsuarioDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { oficinaId = entidad.OficinaId, usuarioId = entidad.UsuarioId }, entidad);
    }

    [HttpGet("{oficinaId:guid}/{usuarioId:guid}")]
    public async Task<ActionResult<OficinaUsuarioDto>> Obtener(Guid oficinaId, Guid usuarioId, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(new OficinaUsuarioClave(oficinaId, usuarioId), cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<OficinaUsuarioDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{oficinaId:guid}/{usuarioId:guid}")]
    public async Task<ActionResult<OficinaUsuarioDto>> Actualizar(
        Guid oficinaId, Guid usuarioId,
        GuardarOficinaUsuarioDto solicitud,
        CancellationToken cancellationToken)
    {
        return Ok(await appService.ActualizarAsync(new OficinaUsuarioClave(oficinaId, usuarioId), solicitud, cancellationToken));
    }

    [HttpDelete("{oficinaId:guid}/{usuarioId:guid}")]
    public async Task<IActionResult> Eliminar(Guid oficinaId, Guid usuarioId, CancellationToken cancellationToken)
    {
        await appService.EliminarAsync(new OficinaUsuarioClave(oficinaId, usuarioId), cancellationToken);
        return NoContent();
    }
}
