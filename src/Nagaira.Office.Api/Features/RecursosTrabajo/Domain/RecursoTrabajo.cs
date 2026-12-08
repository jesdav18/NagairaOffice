using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.RecursosTrabajo.Domain;

public sealed class RecursoTrabajo : IConfiguracionOficina<RecursoTrabajo, RecursoTrabajoDatos>
{
    private RecursoTrabajo()
    {
    }

    public string EstadoDisponibilidad { get; private set; } = "SIN_APROVISIONAR";

    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public long Revision { get; private set; }
    public bool Activo { get; private set; }
    public DateTimeOffset FechaCreacion { get; private set; }
    public DateTimeOffset? FechaModificacion { get; private set; }

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public string Tipo { get; private set; } = string.Empty;

    public string Localizador { get; private set; } = string.Empty;

    public string Configuracion { get; private set; } = string.Empty;

    public Guid? CredencialId { get; private set; }

    public Guid? EntornoEjecucionId { get; private set; }

    public string? ModoComparticion { get; private set; }

    public Guid? AgentePropietarioId { get; private set; }

    public static RecursoTrabajo Crear(Guid oficina, Guid id, RecursoTrabajoDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(oficina != Guid.Empty && id != Guid.Empty, "Oficina e identificador obligatorios.");
        var entidad = new RecursoTrabajo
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

    public void Actualizar(RecursoTrabajoDatos datos, long revision, bool activo, DateTimeOffset fecha)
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

    public RecursoTrabajoDatos DatosActuales() => new(Codigo, Nombre, Descripcion, Tipo, Localizador, Configuracion, CredencialId, EntornoEjecucionId, ModoComparticion, AgentePropietarioId);

    private void Aplicar(RecursoTrabajoDatos datos)
    {
        ReglasRegistro.Texto(datos.Codigo, nameof(Codigo));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Tipo, nameof(Tipo));
        ReglasRegistro.Texto(datos.Localizador, nameof(Localizador));
        ReglasConfiguracion.JsonSeguro(datos.Configuracion, nameof(Configuracion));
        ReglasRegistro.Identificador(datos.CredencialId, nameof(CredencialId));
        ReglasRegistro.Identificador(datos.EntornoEjecucionId, nameof(EntornoEjecucionId));
        ReglasRegistro.Identificador(datos.AgentePropietarioId, nameof(AgentePropietarioId));
        ReglasRegistro.Requerir(datos.ModoComparticion is null or "INDIVIDUAL" or "COMPARTIDO", "Modo de espacio invalido.");
        ReglasRegistro.Requerir(datos.ModoComparticion != "INDIVIDUAL" || datos.AgentePropietarioId.HasValue, "El espacio individual requiere propietario.");
        ReglasRegistro.Requerir(datos.ModoComparticion == "INDIVIDUAL" || datos.AgentePropietarioId is null, "Solo un espacio individual admite propietario.");
        ReglasRegistro.Requerir(datos.ModoComparticion is null || datos.EntornoEjecucionId.HasValue, "Un espacio requiere entorno.");
        ReglasConfiguracion.Localizador(datos.Localizador);
        Codigo = datos.Codigo.Trim();
        Nombre = datos.Nombre.Trim();
        Descripcion = datos.Descripcion;
        Tipo = datos.Tipo.Trim();
        Localizador = datos.Localizador.Trim();
        Configuracion = datos.Configuracion.Trim();
        CredencialId = datos.CredencialId;
        EntornoEjecucionId = datos.EntornoEjecucionId;
        ModoComparticion = datos.ModoComparticion;
        AgentePropietarioId = datos.AgentePropietarioId;
    }
}
