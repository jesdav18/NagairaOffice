using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AccionesHerramientas.Domain;

public sealed class AccionHerramienta : IConfiguracionOficina<AccionHerramienta, AccionHerramientaDatos>
{
    private AccionHerramienta()
    {
    }

    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public long Revision { get; private set; }
    public bool Activo { get; private set; }
    public DateTimeOffset FechaCreacion { get; private set; }
    public DateTimeOffset? FechaModificacion { get; private set; }

    public Guid HerramientaId { get; private set; }

    public string Codigo { get; private set; } = string.Empty;

    public int Version { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string Descripcion { get; private set; } = string.Empty;

    public string EsquemaEntrada { get; private set; } = string.Empty;

    public string EsquemaSalida { get; private set; } = string.Empty;

    public string ConfiguracionOperacion { get; private set; } = string.Empty;

    public string RolesRecursos { get; private set; } = string.Empty;

    public bool RequiereRecurso { get; private set; }

    public bool RequiereEntorno { get; private set; }

    public Guid PermisoRequeridoId { get; private set; }

    public string ClaseEfecto { get; private set; } = string.Empty;

    public string ModoIdempotencia { get; private set; } = string.Empty;

    public int TimeoutSegundos { get; private set; }

    public long MaxResultadoBytes { get; private set; }

    public static AccionHerramienta Crear(Guid oficina, Guid id, AccionHerramientaDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(oficina != Guid.Empty && id != Guid.Empty, "Oficina e identificador obligatorios.");
        var entidad = new AccionHerramienta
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

    public void Actualizar(AccionHerramientaDatos datos, long revision, bool activo, DateTimeOffset fecha)
    {
        if (Revision != revision)
        {
            throw new DomainConflictException("La configuracion cambio. Actualiza antes de guardar.");
        }
        if (datos != DatosActuales())
        {
            throw new DomainConflictException("Crea otra version de la accion para cambiar su contrato.");
        }
        Aplicar(datos);
        Activo = activo;
        Revision++;
        FechaModificacion = fecha;
    }

    public AccionHerramientaDatos DatosActuales() => new(HerramientaId, Codigo, Version, Nombre, Descripcion, EsquemaEntrada, EsquemaSalida, ConfiguracionOperacion, RolesRecursos, RequiereRecurso, RequiereEntorno, PermisoRequeridoId, ClaseEfecto, ModoIdempotencia, TimeoutSegundos, MaxResultadoBytes);

    private void Aplicar(AccionHerramientaDatos datos)
    {
        ReglasRegistro.Identificador(datos.HerramientaId, nameof(HerramientaId));
        ReglasRegistro.Texto(datos.Codigo, nameof(Codigo));
        ReglasRegistro.Requerir(datos.Version > 0, "Version debe ser positivo.");
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Descripcion, nameof(Descripcion));
        ReglasConfiguracion.JsonSeguro(datos.EsquemaEntrada, nameof(EsquemaEntrada));
        ReglasConfiguracion.JsonSeguro(datos.EsquemaSalida, nameof(EsquemaSalida));
        ReglasConfiguracion.JsonSeguro(datos.ConfiguracionOperacion, nameof(ConfiguracionOperacion));
        ReglasConfiguracion.RolesRecursos(datos.RolesRecursos, datos.RequiereRecurso);
        ReglasRegistro.Identificador(datos.PermisoRequeridoId, nameof(PermisoRequeridoId));
        ReglasRegistro.Requerir(datos.ClaseEfecto is "LECTURA" or "ESCRITURA" or "EJECUCION" or "PUBLICACION", "ClaseEfecto invalido.");
        ReglasRegistro.Requerir(datos.ModoIdempotencia is "SIN_GARANTIA" or "CLAVE_EXTERNA" or "CONSULTA_EXTERNA" or "CONTROL_LOCAL", "ModoIdempotencia invalido.");
        ReglasRegistro.Requerir(datos.TimeoutSegundos > 0, "TimeoutSegundos debe ser positivo.");
        ReglasRegistro.Requerir(datos.MaxResultadoBytes > 0, "MaxResultadoBytes debe ser positivo.");
        HerramientaId = datos.HerramientaId;
        Codigo = datos.Codigo.Trim();
        Version = datos.Version;
        Nombre = datos.Nombre.Trim();
        Descripcion = datos.Descripcion.Trim();
        EsquemaEntrada = datos.EsquemaEntrada.Trim();
        EsquemaSalida = datos.EsquemaSalida.Trim();
        ConfiguracionOperacion = datos.ConfiguracionOperacion.Trim();
        RolesRecursos = datos.RolesRecursos.Trim();
        RequiereRecurso = datos.RequiereRecurso;
        RequiereEntorno = datos.RequiereEntorno;
        PermisoRequeridoId = datos.PermisoRequeridoId;
        ClaseEfecto = datos.ClaseEfecto.Trim();
        ModoIdempotencia = datos.ModoIdempotencia.Trim();
        TimeoutSegundos = datos.TimeoutSegundos;
        MaxResultadoBytes = datos.MaxResultadoBytes;
    }
}
