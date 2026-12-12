using Nagaira.Office.Features.CatalogoGrafico.Domain;

namespace Nagaira.Office.Features.CatalogoGrafico.Application;

public sealed class ImportarRecursoDto
{
    public Guid? RecursoId { get; set; }
    public Guid? OficinaId { get; set; }
    public string Nombre { get; set; } = "";
    public Guid CategoriaId { get; set; }
    public string Tipo { get; set; } = "";
    public string Licencia { get; set; } = "";
    public string Autor { get; set; } = "";
    public bool ConfirmaEstandar { get; set; }
}
public sealed record VersionGraficaDto(Guid Id, int Numero, string Hash, string Mime, long Bytes, string Estado, string ManifiestoJson, string InformeJson, string Licencia, string Autor);
public sealed record RecursoGraficoDto(Guid Id, string Nombre, string Categoria, string Tipo, string Alcance, Guid? OficinaId, IReadOnlyList<VersionGraficaDto> Versiones, Guid CategoriaId = default);
public sealed record ArchivoGrafico(Stream Contenido, string Mime, string Hash);
public sealed record InformeGrafico(string Mime, string ManifiestoJson, string InformeJson);
public sealed record OficinaCatalogoDto(Guid Id, string Nombre, bool PuedeEditar);
public sealed record ConfiguracionCatalogoDto(int MaxArchivoBytes, int TamanoPagina, bool Administrador, IReadOnlyList<OficinaCatalogoDto> Oficinas, string[] ExtensionesGlb);
public interface IContextoCatalogo { Task<ConfiguracionCatalogoDto> ObtenerAsync(CancellationToken ct); }
public sealed class CatalogoOptions
{
    public string Directorio { get; set; } = "App_Data/recursos-graficos";
    public int MaxArchivoBytes { get; set; } = 26214400;
    public int MaxTriangulos { get; set; } = 250000;
    public int MaxNodos { get; set; } = 500;
    public long MaxValoresAccesores { get; set; } = 6000000;
    public float MaxDimensionMetros { get; set; } = 100;
    public int MaxTexturaLado { get; set; } = 4096;
    public long MaxPixelesTotales { get; set; } = 33554432;
    public int TamanoPagina { get; set; } = 24;
    public string[] RolesEdicion { get; set; } = ["ADMIN", "EDITOR"];
    public string[] ExtensionesGlb { get; set; } = ["KHR_materials_specular", "KHR_materials_ior", "KHR_materials_clearcoat", "KHR_materials_sheen", "KHR_texture_transform", "KHR_materials_emissive_strength"];
}
public sealed record CategoriaRecursoDto(Guid Id, string Nombre, Guid? OficinaId);
public sealed record GuardarCategoriaDto(string Nombre, Guid? OficinaId);
public interface ICatalogoRepository
{
    Task<IReadOnlyList<CategoriaRecurso>> CategoriasAsync(Guid? oficina, CancellationToken ct);
    Task<CategoriaRecurso?> CategoriaAsync(Guid id, CancellationToken ct);
    Task AgregarCategoriaAsync(CategoriaRecurso categoria, CancellationToken ct);
    Task<IReadOnlyList<RecursoGrafico>> ListarAsync(Guid? oficina, int pagina, int cantidad, CancellationToken ct, string? tipo = null);
    Task<RecursoGrafico?> RecursoAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<VersionRecursoGrafico>> VersionesAsync(Guid recurso, CancellationToken ct);
    Task<VersionRecursoGrafico?> VersionAsync(Guid id, CancellationToken ct);
    Task<IReadOnlyList<VersionRecursoGrafico>> ObtenerVersionesAsync(Guid[] ids, CancellationToken ct);
    Task<IReadOnlyList<RecursoGrafico>> ObtenerRecursosAsync(Guid[] ids, CancellationToken ct);
    Task AgregarAsync(RecursoGrafico recurso, VersionRecursoGrafico version, bool nuevo, CancellationToken ct);
    Task GuardarAsync(CancellationToken ct);
}
public interface IAccesoCatalogo
{
    Task ExigirAsync(Guid? oficina, bool escritura, CancellationToken ct);
}
public interface IAlmacenGrafico
{
    Task GuardarAsync(string clave, byte[] bytes, CancellationToken ct);
    Task<Stream> AbrirAsync(string clave, CancellationToken ct);
}
public interface IValidadorGrafico
{
    InformeGrafico Validar(byte[] bytes, string tipo);
}
public interface ICatalogoAppService
{
    Task<IReadOnlyList<CategoriaRecursoDto>> CategoriasAsync(Guid? oficina, CancellationToken ct);
    Task<CategoriaRecursoDto> CrearCategoriaAsync(GuardarCategoriaDto datos, CancellationToken ct);
    Task<CategoriaRecursoDto> RenombrarCategoriaAsync(Guid id, GuardarCategoriaDto datos, CancellationToken ct);
    Task<ConfiguracionCatalogoDto> ConfiguracionAsync(CancellationToken ct);
    Task<IReadOnlyList<RecursoGraficoDto>> ListarAsync(Guid? oficina, int pagina, CancellationToken ct, string? tipo = null);
    Task<RecursoGraficoDto> ImportarAsync(ImportarRecursoDto datos, Stream archivo, CancellationToken ct);
    Task PublicarAsync(Guid version, bool revisado, CancellationToken ct);
    Task ArchivarAsync(Guid recurso, CancellationToken ct);
    Task<ArchivoGrafico> ArchivoAsync(Guid version, CancellationToken ct, string? variante = null);
}
