using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Permisos.Domain.Entities;

public sealed class Permiso : IRegistro<Guid, PermisoDatos>
{
    private Permiso()
    {
    }

    public Guid Id { get; private set; }

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public bool Activo { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Permiso Crear(PermisoDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Permiso
        {
            Id = Guid.NewGuid(),
            Activo = true
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(PermisoDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Activo = false;
    }

    private void Aplicar(PermisoDatos datos)
    {
        Validar(datos);

        Codigo = datos.Codigo.Trim();
        Nombre = datos.Nombre.Trim();
        Descripcion = datos.Descripcion?.Trim();
    }

    private static void Validar(PermisoDatos datos)
    {
        ReglasRegistro.Texto(datos.Codigo, nameof(Codigo));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
    }
}
