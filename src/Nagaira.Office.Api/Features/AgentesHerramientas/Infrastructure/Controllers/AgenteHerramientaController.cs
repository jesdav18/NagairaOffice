using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.AgentesHerramientas.Application.Dtos;
using Nagaira.Office.Features.AgentesHerramientas.Application.Services.Interfaces;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;

namespace Nagaira.Office.Features.AgentesHerramientas.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class AgenteHerramientaController(IAgenteHerramientaAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<AgenteHerramientaDto>> Crear(GuardarAgenteHerramientaDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { agenteId = entidad.AgenteId, herramientaId = entidad.HerramientaId }, entidad);
    }

    [HttpGet("{agenteId:guid}/{herramientaId:guid}")]
    public async Task<ActionResult<AgenteHerramientaDto>> Obtener(Guid agenteId, Guid herramientaId, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(new AgenteHerramientaClave(agenteId, herramientaId), cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<AgenteHerramientaDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{agenteId:guid}/{herramientaId:guid}")]
    public async Task<ActionResult<AgenteHerramientaDto>> Actualizar(
        Guid agenteId, Guid herramientaId,
        GuardarAgenteHerramientaDto solicitud,
        CancellationToken cancellationToken)
    {
        return Ok(await appService.ActualizarAsync(new AgenteHerramientaClave(agenteId, herramientaId), solicitud, cancellationToken));
    }

    [HttpDelete("{agenteId:guid}/{herramientaId:guid}")]
    public async Task<IActionResult> Eliminar(Guid agenteId, Guid herramientaId, CancellationToken cancellationToken)
    {
        await appService.EliminarAsync(new AgenteHerramientaClave(agenteId, herramientaId), cancellationToken);
        return NoContent();
    }
}
