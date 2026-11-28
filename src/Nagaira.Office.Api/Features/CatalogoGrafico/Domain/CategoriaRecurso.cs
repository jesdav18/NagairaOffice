using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.CatalogoGrafico.Domain;

public sealed class CategoriaRecurso
{
    public Guid Id { get; private set; }
    public string Nombre { get; private set; } = "";
    public Guid? OficinaPropietariaId { get; private set; }
    public static CategoriaRecurso Crear(string nombre, Guid? oficina)
    {
        if (oficina == Guid.Empty) throw new DomainValidationException("Oficina invalida.");
        var item = new CategoriaRecurso { Id = Guid.NewGuid(), OficinaPropietariaId = oficina };
        item.Renombrar(nombre);
        return item;
    }
    public void Renombrar(string nombre)
    {
        if (string.IsNullOrWhiteSpace(nombre) || nombre.Trim().Length > 100)
            throw new DomainValidationException("Indique una categoria de 1 a 100 caracteres.");
        Nombre = nombre.Trim();
    }
}
