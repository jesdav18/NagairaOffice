using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.ModelosCapacidades.Application.Dtos;
using Nagaira.Office.Features.ModelosCapacidades.Application.Services.Interfaces;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;

namespace Nagaira.Office.Features.ModelosCapacidades.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class ModeloCapacidadController(IModeloCapacidadAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ModeloCapacidadDto>> Crear(GuardarModeloCapacidadDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { modeloId = entidad.ModeloId, capacidadId = entidad.CapacidadId }, entidad);
    }

    [HttpGet("{modeloId:guid}/{capacidadId:guid}")]
    public async Task<ActionResult<ModeloCapacidadDto>> Obtener(Guid modeloId, Guid capacidadId, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(new ModeloCapacidadClave(modeloId, capacidadId), cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ModeloCapacidadDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{modeloId:guid}/{capacidadId:guid}")]
    public async Task<ActionResult<ModeloCapacidadDto>> Actualizar(
        Guid modeloId, Guid capacidadId,
        GuardarModeloCapacidadDto solicitud,
        CancellationToken cancellationToken)
    {
        return Ok(await appService.ActualizarAsync(new ModeloCapacidadClave(modeloId, capacidadId), solicitud, cancellationToken));
    }

    [HttpDelete("{modeloId:guid}/{capacidadId:guid}")]
    public async Task<IActionResult> Eliminar(Guid modeloId, Guid capacidadId, CancellationToken cancellationToken)
    {
        await appService.EliminarAsync(new ModeloCapacidadClave(modeloId, capacidadId), cancellationToken);
        return NoContent();
    }
}
