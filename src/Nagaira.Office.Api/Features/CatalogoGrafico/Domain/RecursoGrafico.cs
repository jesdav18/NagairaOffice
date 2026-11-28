using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.CatalogoGrafico.Domain;

public sealed class RecursoGrafico
{
    public Guid Id { get; private set; }
    public Guid? OficinaPropietariaId { get; private set; }
    public string Alcance { get; private set; } = "";
    public string Tipo { get; private set; } = "";
    public string Nombre { get; private set; } = "";
    public Guid CategoriaId { get; private set; }
    public CategoriaRecurso CategoriaReferencia { get; private set; } = null!;
    public string Categoria => CategoriaReferencia.Nombre;
    public bool Activo { get; private set; }
    public DateTimeOffset FechaCreacion { get; private set; }
    public static RecursoGrafico Crear(string nombre, CategoriaRecurso categoria, string tipo, Guid? oficina, DateTimeOffset fecha)
    {
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Length > 150 || categoria is null)
            throw new DomainValidationException("Nombre y categoria son obligatorios (150 y 100 caracteres maximo).");
        if (tipo is not ("OBJETO" or "PERSONAJE" or "FOTO" or "TEXTURA")) throw new DomainValidationException("Tipo de recurso no compatible.");
        if (oficina == Guid.Empty) throw new DomainValidationException("Oficina invalida.");
        if (categoria.OficinaPropietariaId.HasValue && categoria.OficinaPropietariaId != oficina) throw new DomainValidationException("Categoria de otra oficina.");
        return new() { Id = Guid.NewGuid(), Nombre = nombre.Trim(), CategoriaId = categoria.Id, CategoriaReferencia = categoria, Tipo = tipo, OficinaPropietariaId = oficina,
            Alcance = oficina.HasValue ? "OFICINA" : "GLOBAL", Activo = true, FechaCreacion = fecha };
    }
    public void AsignarCategoria(CategoriaRecurso categoria)
    {
        if (categoria.OficinaPropietariaId.HasValue && categoria.OficinaPropietariaId != OficinaPropietariaId)
            throw new DomainValidationException("La categoria pertenece a otra oficina.");
        CategoriaId = categoria.Id;
        CategoriaReferencia = categoria;
    }
    public void Archivar() => Activo = false;
}
public sealed class VersionRecursoGrafico
{
    public Guid Id { get; private set; }
    public Guid RecursoId { get; private set; }
    public int Numero { get; private set; }
    public string ClaveAlmacenamiento { get; private set; } = "";
    public string Hash { get; private set; } = "";
    public string Mime { get; private set; } = "";
    public long Bytes { get; private set; }
    public int VersionEsquema { get; private set; }
    public string ManifiestoJson { get; private set; } = "";
    public string EstadoValidacion { get; private set; } = "";
    public string InformeJson { get; private set; } = "";
    public string Licencia { get; private set; } = "";
    public string Autor { get; private set; } = "";
    public DateTimeOffset FechaCreacion { get; private set; }
    public static VersionRecursoGrafico Crear(Guid id, Guid recurso, int numero, string hash, string mime, long bytes, string manifiesto, string informe, string licencia, string autor, DateTimeOffset fecha)
    {
        if (string.IsNullOrWhiteSpace(licencia) || licencia.Length > 500 || string.IsNullOrWhiteSpace(autor) || autor.Length > 200)
            throw new DomainValidationException("Indique licencia o permiso de uso y autoria.");
        return new() { Id = id, RecursoId = recurso, Numero = numero, ClaveAlmacenamiento = id.ToString("N"), Hash = hash, Mime = mime,
            Bytes = bytes, VersionEsquema = 1, ManifiestoJson = manifiesto, InformeJson = informe, EstadoValidacion = "PENDIENTE_REVISION",
            Licencia = licencia.Trim(), Autor = autor.Trim(), FechaCreacion = fecha };
    }
    public void Publicar(bool revisado)
    {
        if (!revisado) throw new DomainValidationException("Confirme la revision visual de escala, orientacion, pivote y materiales.");
        EstadoValidacion = "PUBLICADA";
    }
}
