using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Capacidades.Domain.Entities;

public sealed class Capacidad : IRegistro<Guid, CapacidadDatos>
{
    private Capacidad()
    {
    }

    public Guid Id { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string Codigo { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public bool Activo { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Capacidad Crear(CapacidadDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Capacidad
        {
            Id = Guid.NewGuid(),
            Activo = true
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(CapacidadDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Activo = false;
    }

    private void Aplicar(CapacidadDatos datos)
    {
        Validar(datos);

        Nombre = datos.Nombre.Trim();
        Codigo = datos.Codigo.Trim();
        Descripcion = datos.Descripcion?.Trim();
    }

    private static void Validar(CapacidadDatos datos)
    {
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Codigo, nameof(Codigo));
    }
}
