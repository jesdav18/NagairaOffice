using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Herramientas.Domain.Entities;

public sealed class Herramienta : IRegistro<Guid, HerramientaDatos>
{
    private Herramienta()
    {
    }

    public Guid Id { get; private set; }

    public Guid? OficinaId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public string Codigo { get; private set; } = string.Empty;

    public string Tipo { get; private set; } = string.Empty;

    public string Configuracion { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaCreacion { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public Guid? ConexionId { get; private set; }
    public long Version { get; private set; } = 1;

    public void ConfigurarConexion(Guid? conexion, long version)
    {
        ReglasRegistro.Requerir(Version == version, "La herramienta cambio. Actualiza antes de guardar.");
        ReglasRegistro.Requerir(OficinaId.HasValue || conexion is null, "Una herramienta global no puede usar conexiones privadas.");
        ConexionId = conexion;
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

    public static Herramienta Crear(HerramientaDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Herramienta
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaCreacion = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(HerramientaDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(OficinaId == datos.OficinaId, "No se puede cambiar la oficina de una herramienta.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        Aplicar(datos);
        Version++;
        FechaModificacion = fecha.ToUniversalTime();
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        Activo = false;
        FechaModificacion = fecha.ToUniversalTime();
    }

    private void Aplicar(HerramientaDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        Nombre = datos.Nombre.Trim();
        Descripcion = datos.Descripcion?.Trim();
        Codigo = datos.Codigo.Trim();
        Tipo = datos.Tipo.Trim();
        Configuracion = datos.Configuracion.Trim();
    }

    private static void Validar(HerramientaDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Codigo, nameof(Codigo));
        ReglasRegistro.Texto(datos.Tipo, nameof(Tipo));
        ReglasRegistro.Texto(datos.Configuracion, nameof(Configuracion));
        ReglasRegistro.Json(datos.Configuracion, nameof(Configuracion));
    }
}
