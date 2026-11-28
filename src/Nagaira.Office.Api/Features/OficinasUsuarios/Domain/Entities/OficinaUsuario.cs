using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;

public sealed class OficinaUsuario : IRegistro<OficinaUsuarioClave, OficinaUsuarioDatos>
{
    private OficinaUsuario()
    {
    }

    public Guid OficinaId { get; private set; }

    public Guid UsuarioId { get; private set; }

    public string Rol { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaIngreso { get; private set; }

    public OficinaUsuarioClave Clave => new(OficinaId, UsuarioId);

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static OficinaUsuario Crear(OficinaUsuarioDatos datos, DateTimeOffset fecha)
    {
        var entidad = new OficinaUsuario
        {
            Activo = true,
            FechaIngreso = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(OficinaUsuarioDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Requerir(OficinaId == datos.OficinaId && UsuarioId == datos.UsuarioId, "La clave compuesta no se puede modificar.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Activo = false;
    }

    private void Aplicar(OficinaUsuarioDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        UsuarioId = datos.UsuarioId;
        Rol = datos.Rol.Trim();
    }

    private static void Validar(OficinaUsuarioDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.UsuarioId, nameof(UsuarioId));
        ReglasRegistro.Texto(datos.Rol, nameof(Rol));
    }
}
