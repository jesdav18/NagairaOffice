using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.Apariencias.Application;

namespace Nagaira.Office.Features.Apariencias.Infrastructure;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AparienciasController(IAparienciasAppService service) : ControllerBase
{
    [HttpDelete("{oficina:guid}/{id:guid}")]
    public async Task<IActionResult> Eliminar(Guid oficina, Guid id, CancellationToken ct)
    { await service.EliminarAsync(oficina, id, ct); return NoContent(); }
    [HttpPost("{oficina:guid}/nombre")]
    public async Task<IActionResult> CambiarNombre(Guid oficina, CambiarNombreOficinaDto datos, CancellationToken ct)
    { await service.CambiarNombreAsync(oficina, datos.Nombre, ct); return NoContent(); }
    [HttpGet("{oficina:guid}")]
    public Task<EstadoAparienciasDto> Listar(Guid oficina, CancellationToken ct) => service.ListarAsync(oficina, ct);
    [HttpGet("{oficina:guid}/{id:guid}/revisiones")]
    public Task<IReadOnlyList<RevisionDto>> Revisiones(Guid oficina, Guid id, CancellationToken ct) => service.RevisionesAsync(oficina, id, ct);
    [HttpGet("{oficina:guid}/{id:guid}")]
    public Task<CargarAparienciaDto> Cargar(Guid oficina, Guid id, [FromQuery] Guid? revision, CancellationToken ct) => service.CargarAsync(oficina, id, revision, ct);
    [HttpPost("{oficina:guid}")]
    [RequestSizeLimit(2_100_000)]
    public Task<CargarAparienciaDto> Guardar(Guid oficina, GuardarAparienciaDto datos, CancellationToken ct) => service.GuardarAsync(oficina, datos, ct);
    [HttpPost("{oficina:guid}/seleccion")]
    public async Task<IActionResult> Seleccionar(Guid oficina, SeleccionarAparienciaDto datos, CancellationToken ct)
    { await service.SeleccionarAsync(oficina, datos, ct); return NoContent(); }
}
