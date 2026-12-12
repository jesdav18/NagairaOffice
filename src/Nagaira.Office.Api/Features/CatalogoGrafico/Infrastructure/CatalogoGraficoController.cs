using Microsoft.AspNetCore.Mvc;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.CatalogoGrafico.Infrastructure;

[ApiController]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CatalogoGraficoController(ICatalogoAppService service) : ControllerBase
{
    [HttpGet("categorias")]
    public Task<IReadOnlyList<CategoriaRecursoDto>> Categorias([FromQuery] Guid? oficinaId, CancellationToken ct) => service.CategoriasAsync(oficinaId, ct);
    [HttpPost("categorias")]
    public Task<CategoriaRecursoDto> CrearCategoria(GuardarCategoriaDto datos, CancellationToken ct) => service.CrearCategoriaAsync(datos, ct);
    [HttpPut("categorias/{id:guid}")]
    public Task<CategoriaRecursoDto> RenombrarCategoria(Guid id, GuardarCategoriaDto datos, CancellationToken ct) => service.RenombrarCategoriaAsync(id, datos, ct);
    [HttpGet("configuracion")]
    public Task<ConfiguracionCatalogoDto> Configuracion(CancellationToken ct) => service.ConfiguracionAsync(ct);
    [HttpGet("")]
    public Task<IReadOnlyList<RecursoGraficoDto>> Listar([FromQuery] Guid? oficinaId, [FromQuery] int pagina, CancellationToken ct, [FromQuery] string? tipo = null) => service.ListarAsync(oficinaId, pagina, ct, tipo);
    [HttpPost("importar")]
    public async Task<RecursoGraficoDto> Importar([FromForm] ImportarRecursoDto datos, IFormFile archivo, CancellationToken ct)
    {
        if (archivo.Length == 0) throw new DomainValidationException("Seleccione un archivo.");
        await using var contenido = archivo.OpenReadStream();
        return await service.ImportarAsync(datos, contenido, ct);
    }
    [HttpPost("versiones/{id:guid}/publicar")]
    public async Task<IActionResult> Publicar(Guid id, [FromBody] PublicarVersionDto datos, CancellationToken ct)
    { await service.PublicarAsync(id, datos.Revisado, ct); return NoContent(); }
    [HttpPost("{id:guid}/archivar")]
    public async Task<IActionResult> Archivar(Guid id, CancellationToken ct)
    { await service.ArchivarAsync(id, ct); return NoContent(); }
    [HttpGet("versiones/{id:guid}/archivo")]
    public async Task<IActionResult> Archivo(Guid id, CancellationToken ct, [FromQuery] string? variante = null)
    {
        var archivo = await service.ArchivoAsync(id, ct, variante);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Content-Security-Policy"] = "default-src 'none'; sandbox";
        Response.Headers.ETag = '"' + archivo.Hash + '"';
        return File(archivo.Contenido, archivo.Mime);
    }
}
public sealed record PublicarVersionDto(bool Revisado);
