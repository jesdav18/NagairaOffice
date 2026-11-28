using System.Text.Json;
using Nagaira.Office.Features.Apariencias.Domain;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Apariencias.Application;

public sealed class AparienciasAppService(IAparienciasRepository repository, IAccesoCatalogo acceso, IRecursosApariencia recursos) : IAparienciasAppService
{
    public async Task EliminarAsync(Guid oficina, Guid id, CancellationToken ct)
    { await acceso.ExigirAsync(oficina, true, ct); await repository.EliminarAsync(oficina, id, ct); }
    public async Task CambiarNombreAsync(Guid oficina, string nombre, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        DocumentoApariencia.Exigir(!string.IsNullOrWhiteSpace(nombre) && nombre.Trim().Length <= 150, "Nombre de oficina invalido.");
        await repository.CambiarNombreAsync(oficina, nombre.Trim(), ct);
    }
    public async Task<EstadoAparienciasDto> ListarAsync(Guid oficina, CancellationToken ct)
    { await acceso.ExigirAsync(oficina, false, ct); return await repository.ListarAsync(oficina, ct); }
    public async Task<IReadOnlyList<RevisionDto>> RevisionesAsync(Guid oficina, Guid id, CancellationToken ct)
    { await acceso.ExigirAsync(oficina, false, ct); await repository.ObtenerAsync(oficina, id, ct); return await repository.RevisionesAsync(id, ct); }
    public async Task<CargarAparienciaDto> CargarAsync(Guid oficina, Guid id, Guid? revision, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, false, ct);
        var apariencia = await repository.ObtenerAsync(oficina, id, ct);
        var saved = await repository.RevisionAsync(id, revision ?? apariencia.RevisionActualId, ct);
        using var json = JsonDocument.Parse(saved.DocumentoJson);
        var document = json.RootElement.GetProperty("document").Clone();
        var resolved = await Resolver(oficina, document, ct);
        var pinned = json.RootElement.GetProperty("resources").EnumerateArray().ToDictionary(r => r.GetProperty("id").GetString()!);
        foreach (var resource in resolved)
            if (!pinned.TryGetValue(resource.Id, out var original) || original.GetProperty("sha256").GetString() != resource.Metadatos.GetProperty("sha256").GetString())
                throw new DomainConflictException("Una dependencia versionada cambio. Restaure el recurso original antes de abrir esta revision.");
        return new(apariencia, new(saved.Id, saved.Numero, saved.FechaCreacion), document, resolved.Select(r => r.Metadatos).ToArray());
    }
    public async Task<CargarAparienciaDto> GuardarAsync(Guid oficina, GuardarAparienciaDto datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        DocumentoApariencia.Exigir(!string.IsNullOrWhiteSpace(datos.Nombre) && datos.Nombre.Trim().Length <= 150, "Nombre de apariencia invalido.");
        DocumentoApariencia.Exigir(datos.Id.HasValue || !datos.RevisionEsperadaId.HasValue, "Una apariencia nueva no tiene revision anterior.");
        var resolved = await Resolver(oficina, datos.Documento, ct);
        return await repository.GuardarAsync(oficina, datos, resolved, ct);
    }
    public async Task SeleccionarAsync(Guid oficina, SeleccionarAparienciaDto datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        await CargarAsync(oficina, datos.Id, null, ct);
        await repository.SeleccionarAsync(oficina, datos, ct);
    }
    private async Task<IReadOnlyList<RecursoEscena>> Resolver(Guid oficina, JsonElement document, CancellationToken ct)
    {
        var refs = DocumentoApariencia.Validar(document);
        var resolved = await recursos.ResolverAsync(oficina, refs, ct);
        DocumentoApariencia.ValidarRecursos(document, resolved.ToDictionary(r => r.Id, r => (r.Tipo, r.Clips)));
        return resolved;
    }
}
