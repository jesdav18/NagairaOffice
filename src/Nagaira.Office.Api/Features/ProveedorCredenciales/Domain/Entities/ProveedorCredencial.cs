using Nagaira.Office.Features.Shared.Domain;
using System.Text.RegularExpressions;

namespace Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;

public sealed class ProveedorCredencial : IRegistro<Guid, ProveedorCredencialDatos>
{
    private ProveedorCredencial()
    {
    }

    public Guid Id { get; private set; }

    public Guid? ProveedorId { get; private set; }

    public Guid OficinaId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string SecretoReferencia { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaRegistro { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public string TipoCredencial { get; private set; } = "API_KEY";
    public string DestinoAutorizado { get; private set; } = "{}";
    public Guid? UsuarioPropietarioId { get; private set; }
    public long Version { get; private set; } = 1;
    public DateTimeOffset? FechaExpiracion { get; private set; }

    public void Configurar(string tipo, string destino, Guid? propietario, DateTimeOffset? expiracion, long version)
    {
        ReglasRegistro.Requerir(version == Version, "La credencial cambio. Actualiza antes de guardar.");
        ReglasRegistro.Texto(tipo, nameof(tipo));
        ReglasConfiguracion.JsonSeguro(destino, nameof(destino));
        TipoCredencial = tipo;
        DestinoAutorizado = destino;
        UsuarioPropietarioId = propietario;
        FechaExpiracion = expiracion;
        Version++;
    }

    internal void Identificar(Guid id)
    {
        ReglasRegistro.Requerir(id != Guid.Empty, "Identificador obligatorio.");
        Id = id;
    }

    internal void ConfigurarDisponibilidad(bool activo)
    {
        Activo = activo;
    }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static ProveedorCredencial Crear(ProveedorCredencialDatos datos, DateTimeOffset fecha)
    {
        var entidad = new ProveedorCredencial
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaRegistro = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(ProveedorCredencialDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaRegistro, fecha, nameof(FechaModificacion));
        ReglasRegistro.Requerir(OficinaId == datos.OficinaId, "OficinaId no se puede cambiar después de crear el registro.");
        ReglasRegistro.Requerir(ProveedorId == datos.ProveedorId, "ProveedorId no se puede cambiar después de crear el registro.");
        Aplicar(datos);
        Version++;
        FechaModificacion = fecha.ToUniversalTime();
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaRegistro, fecha, nameof(FechaModificacion));
        Activo = false;
        FechaModificacion = fecha.ToUniversalTime();
    }

    private void Aplicar(ProveedorCredencialDatos datos)
    {
        Validar(datos);

        ProveedorId = datos.ProveedorId;
        OficinaId = datos.OficinaId;
        Nombre = datos.Nombre.Trim();
        SecretoReferencia = datos.SecretoReferencia.Trim();
    }

    private static void Validar(ProveedorCredencialDatos datos)
    {
        ReglasRegistro.Identificador(datos.ProveedorId, nameof(ProveedorId));
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.SecretoReferencia, nameof(SecretoReferencia));
        ReglasRegistro.Requerir(Regex.IsMatch(datos.SecretoReferencia, "^(env:[A-Z][A-Z0-9_]*|local:[a-f0-9]{32})$", RegexOptions.CultureInvariant),
            "SecretoReferencia debe ser una referencia de secreto, nunca una clave.");
    }
}
