using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.ConexionesHerramientas.Domain;

public sealed class ConexionHerramienta : IConfiguracionOficina<ConexionHerramienta, ConexionHerramientaDatos>
{
    private ConexionHerramienta()
    {
    }

    public string EstadoConexion { get; private set; } = "SIN_VERIFICAR";
    public DateTimeOffset? FechaUltimaVerificacion { get; private set; }
    public DateTimeOffset? FechaUltimoDescubrimiento { get; private set; }

    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public long Revision { get; private set; }
    public bool Activo { get; private set; }
    public DateTimeOffset FechaCreacion { get; private set; }
    public DateTimeOffset? FechaModificacion { get; private set; }

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public string TipoAdaptador { get; private set; } = string.Empty;

    public string Configuracion { get; private set; } = string.Empty;

    public Guid? CredencialId { get; private set; }

    public static ConexionHerramienta Crear(Guid oficina, Guid id, ConexionHerramientaDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(oficina != Guid.Empty && id != Guid.Empty, "Oficina e identificador obligatorios.");
        var entidad = new ConexionHerramienta
        {
            Id = id,
            OficinaId = oficina,
            Revision = 1,
            Activo = true,
            FechaCreacion = fecha
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(ConexionHerramientaDatos datos, long revision, bool activo, DateTimeOffset fecha)
    {
        if (Revision != revision)
        {
            throw new DomainConflictException("La configuracion cambio. Actualiza antes de guardar.");
        }
        Aplicar(datos);
        Activo = activo;
        Revision++;
        FechaModificacion = fecha;
    }

    public ConexionHerramientaDatos DatosActuales() => new(Codigo, Nombre, Descripcion, TipoAdaptador, Configuracion, CredencialId);

    private void Aplicar(ConexionHerramientaDatos datos)
    {
        ReglasRegistro.Texto(datos.Codigo, nameof(Codigo));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.TipoAdaptador, nameof(TipoAdaptador));
        ReglasConfiguracion.JsonSeguro(datos.Configuracion, nameof(Configuracion));
        ReglasRegistro.Identificador(datos.CredencialId, nameof(CredencialId));
        Codigo = datos.Codigo.Trim();
        Nombre = datos.Nombre.Trim();
        Descripcion = datos.Descripcion;
        TipoAdaptador = datos.TipoAdaptador.Trim();
        Configuracion = datos.Configuracion.Trim();
        CredencialId = datos.CredencialId;
    }
}
