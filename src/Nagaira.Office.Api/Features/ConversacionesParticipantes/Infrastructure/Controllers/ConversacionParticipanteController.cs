using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.ConversacionesParticipantes.Application.Dtos;
using Nagaira.Office.Features.ConversacionesParticipantes.Application.Services.Interfaces;
using Nagaira.Office.Features.ConversacionesParticipantes.Domain.Entities;

namespace Nagaira.Office.Features.ConversacionesParticipantes.Infrastructure.Controllers;

[ApiController]
[Route("[controller]")]
public sealed class ConversacionParticipanteController(IConversacionParticipanteAppService appService) : ControllerBase
{
    [HttpPost]
    public async Task<ActionResult<ConversacionParticipanteDto>> Crear(GuardarConversacionParticipanteDto solicitud, CancellationToken cancellationToken)
    {
        var entidad = await appService.CrearAsync(solicitud, cancellationToken);
        return CreatedAtAction(nameof(Obtener), new { conversacionId = entidad.ConversacionId, agenteId = entidad.AgenteId }, entidad);
    }

    [HttpGet("{conversacionId:guid}/{agenteId:guid}")]
    public async Task<ActionResult<ConversacionParticipanteDto>> Obtener(Guid conversacionId, Guid agenteId, CancellationToken cancellationToken)
    {
        return Ok(await appService.ObtenerAsync(new ConversacionParticipanteClave(conversacionId, agenteId), cancellationToken));
    }

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ConversacionParticipanteDto>>> Listar(CancellationToken cancellationToken)
    {
        return Ok(await appService.ListarAsync(cancellationToken));
    }

    [HttpPut("{conversacionId:guid}/{agenteId:guid}")]
    public async Task<ActionResult<ConversacionParticipanteDto>> Actualizar(
        Guid conversacionId, Guid agenteId,
        GuardarConversacionParticipanteDto solicitud,
        CancellationToken cancellationToken)
    {
        return Ok(await appService.ActualizarAsync(new ConversacionParticipanteClave(conversacionId, agenteId), solicitud, cancellationToken));
    }

    [HttpDelete("{conversacionId:guid}/{agenteId:guid}")]
    public async Task<IActionResult> Eliminar(Guid conversacionId, Guid agenteId, CancellationToken cancellationToken)
    {
        await appService.EliminarAsync(new ConversacionParticipanteClave(conversacionId, agenteId), cancellationToken);
        return NoContent();
    }
}
