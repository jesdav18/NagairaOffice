using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.EntornosEjecucion.Domain;

public sealed class EntornoEjecucion : IConfiguracionOficina<EntornoEjecucion, EntornoEjecucionDatos>
{
    private EntornoEjecucion()
    {
    }

    public Guid Id { get; private set; }
    public Guid OficinaId { get; private set; }
    public long Revision { get; private set; }
    public bool Activo { get; private set; }
    public DateTimeOffset FechaCreacion { get; private set; }
    public DateTimeOffset? FechaModificacion { get; private set; }

    public string Codigo { get; private set; } = string.Empty;

    public string Nombre { get; private set; } = string.Empty;

    public string TipoAdaptador { get; private set; } = string.Empty;

    public string Configuracion { get; private set; } = string.Empty;

    public Guid? CredencialId { get; private set; }

    public int LimiteCpuMillicores { get; private set; }

    public long LimiteMemoriaBytes { get; private set; }

    public long LimiteDiscoBytes { get; private set; }

    public int LimiteProcesos { get; private set; }

    public int TiempoMaximoSegundos { get; private set; }

    public string PoliticaRed { get; private set; } = string.Empty;

    public string PoliticaArchivos { get; private set; } = string.Empty;

    public string PoliticaOperaciones { get; private set; } = string.Empty;

    public string VariablesEntorno { get; private set; } = string.Empty;

    public string ModoPersistencia { get; private set; } = string.Empty;

    public int RetencionSegundos { get; private set; }

    public static EntornoEjecucion Crear(Guid oficina, Guid id, EntornoEjecucionDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(oficina != Guid.Empty && id != Guid.Empty, "Oficina e identificador obligatorios.");
        var entidad = new EntornoEjecucion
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

    public void Actualizar(EntornoEjecucionDatos datos, long revision, bool activo, DateTimeOffset fecha)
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

    public EntornoEjecucionDatos DatosActuales() => new(Codigo, Nombre, TipoAdaptador, Configuracion, CredencialId, LimiteCpuMillicores, LimiteMemoriaBytes, LimiteDiscoBytes, LimiteProcesos, TiempoMaximoSegundos, PoliticaRed, PoliticaArchivos, PoliticaOperaciones, VariablesEntorno, ModoPersistencia, RetencionSegundos);

    private void Aplicar(EntornoEjecucionDatos datos)
    {
        ReglasRegistro.Texto(datos.Codigo, nameof(Codigo));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.TipoAdaptador, nameof(TipoAdaptador));
        ReglasConfiguracion.JsonSeguro(datos.Configuracion, nameof(Configuracion));
        ReglasRegistro.Identificador(datos.CredencialId, nameof(CredencialId));
        ReglasRegistro.Requerir(datos.LimiteCpuMillicores > 0, "LimiteCpuMillicores debe ser positivo.");
        ReglasRegistro.Requerir(datos.LimiteMemoriaBytes > 0, "LimiteMemoriaBytes debe ser positivo.");
        ReglasRegistro.Requerir(datos.LimiteDiscoBytes > 0, "LimiteDiscoBytes debe ser positivo.");
        ReglasRegistro.Requerir(datos.LimiteProcesos > 0, "LimiteProcesos debe ser positivo.");
        ReglasRegistro.Requerir(datos.TiempoMaximoSegundos > 0, "TiempoMaximoSegundos debe ser positivo.");
        ReglasConfiguracion.JsonSeguro(datos.PoliticaRed, nameof(PoliticaRed));
        ReglasConfiguracion.JsonSeguro(datos.PoliticaArchivos, nameof(PoliticaArchivos));
        ReglasConfiguracion.JsonSeguro(datos.PoliticaOperaciones, nameof(PoliticaOperaciones));
        ReglasConfiguracion.JsonSeguro(datos.VariablesEntorno, nameof(VariablesEntorno));
        ReglasRegistro.Requerir(datos.ModoPersistencia is "EFIMERO" or "REANUDABLE", "ModoPersistencia invalido.");
        ReglasRegistro.Requerir(datos.RetencionSegundos >= 0, "RetencionSegundos no puede ser negativo.");
        Codigo = datos.Codigo.Trim();
        Nombre = datos.Nombre.Trim();
        TipoAdaptador = datos.TipoAdaptador.Trim();
        Configuracion = datos.Configuracion.Trim();
        CredencialId = datos.CredencialId;
        LimiteCpuMillicores = datos.LimiteCpuMillicores;
        LimiteMemoriaBytes = datos.LimiteMemoriaBytes;
        LimiteDiscoBytes = datos.LimiteDiscoBytes;
        LimiteProcesos = datos.LimiteProcesos;
        TiempoMaximoSegundos = datos.TiempoMaximoSegundos;
        PoliticaRed = datos.PoliticaRed.Trim();
        PoliticaArchivos = datos.PoliticaArchivos.Trim();
        PoliticaOperaciones = datos.PoliticaOperaciones.Trim();
        VariablesEntorno = datos.VariablesEntorno.Trim();
        ModoPersistencia = datos.ModoPersistencia.Trim();
        RetencionSegundos = datos.RetencionSegundos;
    }
}
