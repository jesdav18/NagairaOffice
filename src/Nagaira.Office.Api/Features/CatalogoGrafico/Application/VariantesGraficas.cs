namespace Nagaira.Office.Features.CatalogoGrafico.Application;

public sealed record VarianteGrafica(string HashOriginal, string Hash, long Bytes);

public interface IVariantesGraficas
{
    VarianteGrafica? Obtener(string hashOriginal);
    Task<ArchivoGrafico> AbrirAsync(string hashOriginal, string hashVariante, CancellationToken ct);
}
