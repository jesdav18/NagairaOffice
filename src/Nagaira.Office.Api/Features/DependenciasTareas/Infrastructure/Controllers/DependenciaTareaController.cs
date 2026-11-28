using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.DependenciasTareas.Application.Dtos;
using Nagaira.Office.Features.DependenciasTareas.Application.Services.Interfaces;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;

namespace Nagaira.Office.Features.DependenciasTareas.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class DependenciaTareaController(IDependenciaTareaAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<DependenciaTareaDto>> Crear(GuardarDependenciaTareaDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { tareaId = entidad.TareaId, tareaPredecesoraId = entidad.TareaPredecesoraId }, entidad);
    }

    [HttpGet("{tareaId:guid}/{tareaPredecesoraId:guid}")]
    public async Task<ActionResult<DependenciaTareaDto>> Obtener(Guid tareaId, Guid tareaPredecesoraId, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(new DependenciaTareaClave(tareaId, tareaPredecesoraId), cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<DependenciaTareaDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{tareaId:guid}/{tareaPredecesoraId:guid}")]
    public async Task<ActionResult<DependenciaTareaDto>> Actualizar(
        Guid tareaId, Guid tareaPredecesoraId,
        GuardarDependenciaTareaDto solicitud,
        CancellationToken cancellationToken)
    {
        return Ok(await appService.ActualizarAsync(new DependenciaTareaClave(tareaId, tareaPredecesoraId), solicitud, cancellationToken));
    }

    [HttpDelete("{tareaId:guid}/{tareaPredecesoraId:guid}")]
    public async Task<IActionResult> Eliminar(Guid tareaId, Guid tareaPredecesoraId, CancellationToken cancellationToken)
    {
        await appService.EliminarAsync(new DependenciaTareaClave(tareaId, tareaPredecesoraId), cancellationToken);
        return NoContent();
    }
}
