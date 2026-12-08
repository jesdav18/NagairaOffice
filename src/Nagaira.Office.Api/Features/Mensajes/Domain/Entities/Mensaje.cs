using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Mensajes.Domain.Entities;

public sealed class Mensaje : IRegistro<Guid, MensajeDatos>
{
    public Guid? InvocacionHerramientaId { get; private set; }
    public string? FormatoContenido { get; private set; }

    public string? Tipo { get; private set; }
    public Guid? UsuarioEmisorId { get; private set; }
    public Guid? AgenteDestinatarioId { get; private set; }
    public Guid? EjecucionId { get; private set; }
    public Guid? TareaId { get; private set; }
    public long? Secuencia { get; private set; }
    public string? ClaveOperacion { get; private set; }

    internal void ConfigurarOrquestacion(string? tipo, Guid? usuarioEmisorId, Guid? agenteDestinatarioId, Guid? ejecucionId, Guid? tareaId, long? secuencia, string? claveOperacion)
    {
        Tipo = tipo;
        UsuarioEmisorId = usuarioEmisorId;
        AgenteDestinatarioId = agenteDestinatarioId;
        EjecucionId = ejecucionId;
        TareaId = tareaId;
        Secuencia = secuencia;
        ClaveOperacion = claveOperacion;
    }

    private Mensaje()
    {
    }

    public Guid Id { get; private set; }

    public Guid ConversacionId { get; private set; }

    public Guid? AgenteEmisorId { get; private set; }

    public string Contenido { get; private set; } = string.Empty;

    public DateTimeOffset FechaEnvio { get; private set; }

    public bool Activo { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Mensaje Crear(MensajeDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Mensaje
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaEnvio = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(MensajeDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(ClaveOperacion is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(ClaveOperacion is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Activo = false;
    }

    private void Aplicar(MensajeDatos datos)
    {
        Validar(datos);

        ConversacionId = datos.ConversacionId;
        AgenteEmisorId = datos.AgenteEmisorId;
        Contenido = datos.Contenido.Trim();
    }

    private static void Validar(MensajeDatos datos)
    {
        ReglasRegistro.Identificador(datos.ConversacionId, nameof(ConversacionId));
        ReglasRegistro.Identificador(datos.AgenteEmisorId, nameof(AgenteEmisorId));
        ReglasRegistro.Texto(datos.Contenido, nameof(Contenido));
    }
}
