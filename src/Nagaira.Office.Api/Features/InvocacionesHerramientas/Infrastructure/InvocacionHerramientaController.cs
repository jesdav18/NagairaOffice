using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Infrastructure;

[ApiController]
[Authorize(Roles = "ADMIN")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InvocacionHerramientaController(InvocacionHerramientaAppService motor) : ControllerBase
{
    [HttpPost("{oficina:guid}")]
    public Task<InvocacionHerramienta> Ejecutar(Guid oficina, SolicitarHerramienta solicitud, CancellationToken ct)
        => motor.EjecutarAsync(oficina, solicitud, ct);

    [HttpPost("{oficina:guid}/{id:guid}/reintentar")]
    public Task<InvocacionHerramienta> Reintentar(Guid oficina, Guid id, CancellationToken ct)
        => motor.ReintentarAsync(oficina, id, ct);

    [HttpGet("{oficina:guid}/{ejecucion:guid}")]
    public Task<IReadOnlyList<InvocacionHerramienta>> Listar(Guid oficina, Guid ejecucion, CancellationToken ct)
        => motor.ListarAsync(oficina, ejecucion, ct);

    [HttpPost("{oficina:guid}/{id:guid}/decision")]
    public async Task<IActionResult> Decidir(Guid oficina, Guid id, DecisionHerramienta decision, CancellationToken ct)
    {
        await motor.DecidirAsync(oficina, id, Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!), decision.Aprobar, ct, decision.Motivo);
        return NoContent();
    }
}

public sealed record DecisionHerramienta(bool Aprobar, string? Motivo);
