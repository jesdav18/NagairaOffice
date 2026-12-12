using System.Text.Json;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.CatalogoGrafico.Infrastructure;

public sealed class VariantesGraficas : IVariantesGraficas
{
    private readonly string directorio;
    private readonly Lazy<IReadOnlyDictionary<string, VarianteGrafica>> variantes;
    private readonly ILogger<VariantesGraficas> logger;

    public VariantesGraficas(IWebHostEnvironment environment, ILogger<VariantesGraficas> logger)
    {
        directorio = Path.Combine(environment.ContentRootPath, "Graphics", "variants");
        this.logger = logger;
        variantes = new Lazy<IReadOnlyDictionary<string, VarianteGrafica>>(LeerManifiesto);
    }

    public VarianteGrafica? Obtener(string hashOriginal) => variantes.Value.GetValueOrDefault(hashOriginal);

    public Task<ArchivoGrafico> AbrirAsync(string hashOriginal, string hashVariante, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var variante = Obtener(hashOriginal);
        if (variante is null || !string.Equals(variante.Hash, hashVariante, StringComparison.Ordinal))
            throw new ResourceNotFoundException("La variante no corresponde a esta version del recurso.");
        var ruta = Path.Combine(directorio, variante.Hash + ".glb");
        if (!File.Exists(ruta)) throw new ResourceNotFoundException("La variante grafica no esta disponible.");
        Stream contenido = new FileStream(ruta, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.Read,
            Options = FileOptions.Asynchronous
        });
        return Task.FromResult(new ArchivoGrafico(contenido, "model/gltf-binary", variante.Hash));
    }

    private IReadOnlyDictionary<string, VarianteGrafica> LeerManifiesto()
    {
        var resultado = new Dictionary<string, VarianteGrafica>(StringComparer.Ordinal);
        var ruta = Path.Combine(directorio, "manifest.json");
        if (!File.Exists(ruta)) return resultado;
        try
        {
            using var documento = JsonDocument.Parse(File.ReadAllBytes(ruta));
            if (documento.RootElement.GetProperty("schemaVersion").GetInt32() != 1)
                throw new InvalidDataException("Version de manifiesto grafico incompatible.");
            foreach (var entrada in documento.RootElement.GetProperty("entries").EnumerateArray())
            {
                var original = entrada.GetProperty("originalHash").GetString()!;
                var hash = entrada.GetProperty("hash").GetString()!;
                var bytes = entrada.GetProperty("bytes").GetInt64();
                if (!EsHash(original) || !EsHash(hash) || bytes <= 0 || bytes >= entrada.GetProperty("originalBytes").GetInt64())
                    throw new InvalidDataException("Identidad o tamano de variante invalido.");
                var archivo = new FileInfo(Path.Combine(directorio, hash + ".glb"));
                if (!archivo.Exists || archivo.Length != bytes)
                {
                    logger.LogWarning("Variante grafica {Hash} ausente o incompleta; se conserva el original", hash);
                    continue;
                }
                resultado.Add(original, new VarianteGrafica(original, hash, bytes));
            }
            logger.LogInformation("Variantes graficas disponibles: {Cantidad}", resultado.Count);
            return resultado;
        }
        catch (Exception error) when (error is IOException or JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException)
        {
            logger.LogWarning(error, "No se pudo cargar el manifiesto de variantes; se conservan los originales");
            return new Dictionary<string, VarianteGrafica>();
        }
    }

    private static bool EsHash(string valor) => valor.Length == 64 && valor.All(caracter => caracter is >= '0' and <= '9' or >= 'a' and <= 'f');
}
