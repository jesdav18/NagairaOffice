using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Usuarios.Domain.Entities;

public sealed class Usuario : IRegistro<Guid, UsuarioDatos>
{
    private Usuario()
    {
    }

    public Guid Id { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public string IdentidadExterna { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaCreacion { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Usuario Crear(UsuarioDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Usuario
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaCreacion = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(UsuarioDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Activo = false;
    }

    private void Aplicar(UsuarioDatos datos)
    {
        Validar(datos);

        Nombre = datos.Nombre.Trim();
        Email = datos.Email.Trim();
        IdentidadExterna = datos.IdentidadExterna.Trim();
    }

    private static void Validar(UsuarioDatos datos)
    {
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Email, nameof(Email));
        ReglasRegistro.Texto(datos.IdentidadExterna, nameof(IdentidadExterna));
        ReglasRegistro.Email(datos.Email);
    }
}
