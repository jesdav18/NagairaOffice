using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Conversaciones.Domain.Entities;

public sealed class Conversacion : IRegistro<Guid, ConversacionDatos>
{
    public Guid? UsuarioCreadorId { get; private set; }
    public Guid? PoliticaOrquestacionId { get; private set; }

    internal void ConfigurarOrquestacion(Guid? usuarioCreadorId, Guid? politicaOrquestacionId)
    {
        UsuarioCreadorId = usuarioCreadorId;
        PoliticaOrquestacionId = politicaOrquestacionId;
    }

    internal void Identificar(Guid id) { ReglasRegistro.Identificador(id, nameof(id)); Id = id; }

    internal void RestaurarTrasResultadoConfirmado(DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(Estado == "BLOQUEADA",
            "La recuperacion requiere un bloqueo previo con resultado confirmado.");
        Estado = "ACTIVA";
        FechaModificacion = ahora.ToUniversalTime();
        Version++;
    }

    internal void TransicionarOrquestacion(string estado, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(PoliticaOrquestacionId.HasValue && Activo,
            "La conversacion no pertenece al flujo de orquestacion.");
        if (Estado == estado)
        {
            return;
        }

        var permitido = (Estado, estado) switch
        {
            ("ACTIVA", "PAUSADA" or "BLOQUEADA" or "CANCELADA" or "ACEPTADA") => true,
            ("PAUSADA", "ACTIVA" or "CANCELADA") => true,
            ("BLOQUEADA", "CANCELADA") => true,
            _ => false
        };
        ReglasRegistro.Requerir(permitido, $"Transicion de conversacion invalida: {Estado} -> {estado}.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, ahora, nameof(FechaModificacion));
        Estado = estado;
        Version = checked(Version + 1);
        FechaModificacion = ahora.ToUniversalTime();
    }

    private Conversacion()
    {
    }

    public Guid Id { get; private set; }

    public long Version { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid? SolicitudId { get; private set; }

    public DateTimeOffset FechaCreacion { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public string Estado { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Conversacion Crear(ConversacionDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Conversacion
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaCreacion = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(ConversacionDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(PoliticaOrquestacionId is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        ReglasRegistro.Requerir(OficinaId == datos.OficinaId, "OficinaId no se puede cambiar después de crear el registro.");
        Aplicar(datos);
        FechaModificacion = fecha.ToUniversalTime();
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(PoliticaOrquestacionId is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        Activo = false;
        FechaModificacion = fecha.ToUniversalTime();
    }

    private void Aplicar(ConversacionDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        SolicitudId = datos.SolicitudId;
        Estado = datos.Estado.Trim();
    }

    private static void Validar(ConversacionDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.SolicitudId, nameof(SolicitudId));
        ReglasRegistro.Texto(datos.Estado, nameof(Estado));
    }
}
