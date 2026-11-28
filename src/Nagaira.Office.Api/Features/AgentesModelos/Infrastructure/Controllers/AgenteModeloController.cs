using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.AgentesModelos.Application.Dtos;
using Nagaira.Office.Features.AgentesModelos.Application.Services.Interfaces;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;

namespace Nagaira.Office.Features.AgentesModelos.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class AgenteModeloController(IAgenteModeloAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AgenteModeloDto>> Crear(GuardarAgenteModeloDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { agenteId = entidad.AgenteId, modeloId = entidad.ModeloId }, entidad);
    }

    [HttpGet("{agenteId:guid}/{modeloId:guid}")]
    public async Task<ActionResult<AgenteModeloDto>> Obtener(Guid agenteId, Guid modeloId, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(new AgenteModeloClave(agenteId, modeloId), cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AgenteModeloDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{agenteId:guid}/{modeloId:guid}")]
    public async Task<ActionResult<AgenteModeloDto>> Actualizar(
        Guid agenteId, Guid modeloId,
        GuardarAgenteModeloDto solicitud,
        CancellationToken cancellationToken)
    {
        return Ok(await appService.ActualizarAsync(new AgenteModeloClave(agenteId, modeloId), solicitud, cancellationToken));
    }

    [HttpDelete("{agenteId:guid}/{modeloId:guid}")]
    public async Task<IActionResult> Eliminar(Guid agenteId, Guid modeloId, CancellationToken cancellationToken)
    {
        await appService.EliminarAsync(new AgenteModeloClave(agenteId, modeloId), cancellationToken);
        return NoContent();
    }
}
