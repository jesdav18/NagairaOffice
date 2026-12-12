using System.Text.Json;
using Nagaira.Office.Features.Apariencias.Application;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Apariencias.Infrastructure;

public sealed class RecursosApariencia(ICatalogoRepository catalogo, IWebHostEnvironment environment, IConfiguration configuration, IVariantesGraficas variantes) : IRecursosApariencia
{
    public async Task<IReadOnlyList<RecursoEscena>> ResolverAsync(Guid oficina, IReadOnlySet<string> ids, CancellationToken ct)
    {
        using var manifest = JsonDocument.Parse(await File.ReadAllTextAsync(Path.Combine(environment.WebRootPath, "scene", "resources.json"), ct));
        var shipped = manifest.RootElement.GetProperty("resources").EnumerateArray().ToDictionary(r => r.GetProperty("id").GetString()!);
        var result = new List<RecursoEscena>();
        var references = new Dictionary<string, Guid>();
        foreach (var id in ids)
        {
            var reference = shipped.TryGetValue(id, out var item) ? item.GetProperty("catalogVersionId").GetString()! : id;
            if (!Guid.TryParse(reference, out var versionId)) throw new DomainValidationException("Recurso de escena desconocido.");
            references.Add(id, versionId);
        }
        var versions = (await catalogo.ObtenerVersionesAsync(references.Values.Distinct().ToArray(), ct)).ToDictionary(v => v.Id);
        var resources = (await catalogo.ObtenerRecursosAsync(versions.Values.Select(v => v.RecursoId).Distinct().ToArray(), ct)).ToDictionary(r => r.Id);
        foreach (var (id, versionId) in references)
        {
            if (!versions.TryGetValue(versionId, out var version)) throw new DomainValidationException("Version de recurso inexistente.");
            if (!resources.TryGetValue(version.RecursoId, out var resource)) throw new DomainValidationException("Recurso inexistente.");
            if (resource.OficinaPropietariaId.HasValue && resource.OficinaPropietariaId != oficina) throw new AccesoDenegadoException("La apariencia contiene recursos privados de otra oficina.");
            if (version.EstadoValidacion != "PUBLICADA") throw new DomainValidationException("La apariencia solo admite versiones publicadas.");
            using var metadata = JsonDocument.Parse(version.ManifiestoJson);
            var m = metadata.RootElement;
            var clips = m.TryGetProperty("animaciones", out var animations) ? animations.EnumerateArray().Select(a => a.GetProperty("nombre").GetString()!).ToArray() : [];
            var definition = new Dictionary<string, object?> {
                ["id"] = id, ["catalogVersionId"] = versionId, ["name"] = resource.Nombre, ["uri"] = "/" + configuration["Endpoints:Features:CatalogoGrafico"]!.Trim('/') + "/versiones/" + versionId + "/archivo",
                ["sha256"] = version.Hash, ["scope"] = resource.Alcance, ["officeId"] = resource.OficinaPropietariaId,
                ["type"] = resource.Tipo, ["mime"] = version.Mime, ["clips"] = clips,
                ["pivot"] = m.TryGetProperty("pivote", out var pivot) ? pivot.Clone() : new[] { 0, 0, 0 }
            };
            var variante = variantes.Obtener(version.Hash);
            if (variante is not null)
                definition["optimized"] = new {
                    originalSha256 = version.Hash,
                    sha256 = variante.Hash,
                    uri = definition["uri"] + "?variante=" + variante.Hash,
                    bytes = variante.Bytes
                };
            if (m.TryGetProperty("minimo", out var min)) definition["bounds"] = new { min = min.Clone(), max = m.GetProperty("maximo").Clone() };
            if (m.TryGetProperty("espacio", out var space) && space.ValueKind == JsonValueKind.Object) definition["space"] = space.Clone();
            result.Add(new(id, resource.Tipo, JsonSerializer.SerializeToElement(definition), clips));
        }
        return result;
    }
}
