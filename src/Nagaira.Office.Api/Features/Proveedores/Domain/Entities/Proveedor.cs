using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Proveedores.Domain.Entities;

public sealed class Proveedor : IRegistro<Guid, ProveedorDatos>
{
    private Proveedor()
    {
    }

    public Guid Id { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string Codigo { get; private set; } = string.Empty;

    public string UrlBase { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaCreacion { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Proveedor Crear(ProveedorDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Proveedor
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaCreacion = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(ProveedorDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        Aplicar(datos);
        FechaModificacion = fecha.ToUniversalTime();
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        Activo = false;
        FechaModificacion = fecha.ToUniversalTime();
    }

    private void Aplicar(ProveedorDatos datos)
    {
        Validar(datos);

        Nombre = datos.Nombre.Trim();
        Codigo = datos.Codigo.Trim();
        UrlBase = datos.UrlBase.Trim();
    }

    private static void Validar(ProveedorDatos datos)
    {
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Codigo, nameof(Codigo));
        ReglasRegistro.Texto(datos.UrlBase, nameof(UrlBase));
        ReglasRegistro.Url(datos.UrlBase, nameof(UrlBase));
    }
}
