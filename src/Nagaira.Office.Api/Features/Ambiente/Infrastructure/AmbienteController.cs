using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Ambiente.Application;
using Nagaira.Office.Features.Ambiente.Domain;

namespace Nagaira.Office.Features.Ambiente.Infrastructure;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed partial class AmbienteController(IAmbienteAppService service, IRuntimeAmbientalAppService runtime) : ControllerBase
{
    [HttpGet("{oficina:guid}")]
    public Task<CuadroAmbiental> Estado(Guid oficina, CancellationToken ct) => service.EstadoAsync(oficina, ct);
    [HttpGet("{oficina:guid}/agentes")]
    public Task<IReadOnlyList<EstadoAgente>> Agentes(Guid oficina, CancellationToken ct) => service.AgentesAsync(oficina, ct);
    [HttpPost("{oficina:guid}/iniciar")]
    public Task<CuadroAmbiental> Iniciar(Guid oficina, InicioAmbientalDto datos, CancellationToken ct) => service.IniciarAsync(oficina, datos.RevisionId, ct);
    [HttpPost("{oficina:guid}/detener")]
    public Task<CuadroAmbiental> Detener(Guid oficina, CancellationToken ct) => service.DetenerAsync(oficina, ct);
    [HttpPost("{oficina:guid}/accion")]
    public Task<CuadroAmbiental> Ordenar(Guid oficina, OrdenAmbiental datos, CancellationToken ct) => service.OrdenarAsync(oficina, datos, ct);
}
public sealed record InicioAmbientalDto(Guid RevisionId);
