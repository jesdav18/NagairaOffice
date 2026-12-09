using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Tareas.Domain.Entities;

public sealed class Tarea : IRegistro<Guid, TareaDatos>
{
    public string? CriteriosAceptacion { get; private set; }
    public Guid? MensajeOrigenId { get; private set; }
    public int? IndiceEnDecision { get; private set; }

    internal void ConfigurarOrquestacion(string? criteriosAceptacion, Guid? mensajeOrigenId, int? indiceEnDecision)
    {
        CriteriosAceptacion = criteriosAceptacion;
        MensajeOrigenId = mensajeOrigenId;
        IndiceEnDecision = indiceEnDecision;
    }

    internal void RestaurarTrasResultadoConfirmado(bool pausada, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(Estado is "BLOQUEADA" or "PAUSADA" or "EN_CURSO" or "PENDIENTE",
            "La tarea ya no admite recuperar esta intervencion.");
        Estado = pausada ? "PAUSADA" : "PENDIENTE";
        FechaFinalizacion = null;
        FechaModificacion = ahora.ToUniversalTime();
        Version++;
    }

    internal void ReactivarPorUsuario(DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(Activo && MensajeOrigenId.HasValue && AgenteId.HasValue
            && Estado is "BLOQUEADA" or "FALLIDA",
            "La tarea no admite reactivacion explicita.");
        Estado = "PENDIENTE";
        FechaFinalizacion = null;
        FechaModificacion = ahora.ToUniversalTime();
        Version = checked(Version + 1);
    }

    internal void TransicionarOrquestacion(string estado, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(MensajeOrigenId.HasValue && Activo,
            "La tarea no pertenece al flujo de orquestacion.");
        if (Estado == estado)
        {
            return;
        }

        var permitido = (Estado, estado) switch
        {
            ("PENDIENTE", "EN_CURSO" or "BLOQUEADA" or "FALLIDA" or "PAUSADA" or "CANCELADA") => true,
            ("EN_CURSO", "EN_REVISION" or "BLOQUEADA" or "FALLIDA" or "PAUSADA" or "PENDIENTE" or "CANCELADA") => true,
            ("EN_REVISION", "ACEPTADA" or "REQUIERE_CAMBIOS" or "CANCELADA") => true,
            ("REQUIERE_CAMBIOS", "PENDIENTE" or "CANCELADA") => true,
            ("PAUSADA", "PENDIENTE" or "BLOQUEADA" or "FALLIDA" or "CANCELADA") => true,
            ("BLOQUEADA" or "FALLIDA", "CANCELADA") => true,
            _ => false
        };
        ReglasRegistro.Requerir(permitido, $"Transicion de tarea invalida: {Estado} -> {estado}.");
        ReglasRegistro.Requerir(AgenteId.HasValue, "La tarea requiere un agente responsable.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaRegistro, ahora, nameof(FechaModificacion));
        Estado = estado;
        Version = checked(Version + 1);
        FechaModificacion = ahora.ToUniversalTime();
        FechaFinalizacion = estado is "ACEPTADA" or "CANCELADA" or "FALLIDA"
            ? ahora.ToUniversalTime()
            : null;
    }

    private Tarea()
    {
    }

    public Guid Id { get; private set; }

    public long Version { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid SolicitudId { get; private set; }

    public Guid? TareaPadreId { get; private set; }

    public Guid? AgenteId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public int Prioridad { get; private set; }

    public string Estado { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaRegistro { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public DateTimeOffset? FechaFinalizacion { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Tarea Crear(TareaDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Tarea
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaRegistro = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(TareaDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(MensajeOrigenId is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaRegistro, fecha, nameof(FechaModificacion));
        ReglasRegistro.Requerir(OficinaId == datos.OficinaId, "OficinaId no se puede cambiar después de crear el registro.");
        ReglasRegistro.Requerir(SolicitudId == datos.SolicitudId, "SolicitudId no se puede cambiar después de crear el registro.");
        Aplicar(datos);
        FechaModificacion = fecha.ToUniversalTime();
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(MensajeOrigenId is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaRegistro, fecha, nameof(FechaModificacion));
        Activo = false;
        FechaModificacion = fecha.ToUniversalTime();
    }

    private void Aplicar(TareaDatos datos)
    {
        Validar(datos);
        ReglasRegistro.Cronologia(FechaRegistro, datos.FechaFinalizacion, nameof(FechaFinalizacion));
        OficinaId = datos.OficinaId;
        SolicitudId = datos.SolicitudId;
        TareaPadreId = datos.TareaPadreId;
        AgenteId = datos.AgenteId;
        Nombre = datos.Nombre.Trim();
        Descripcion = datos.Descripcion?.Trim();
        Prioridad = datos.Prioridad;
        Estado = datos.Estado.Trim();
        FechaFinalizacion = datos.FechaFinalizacion?.ToUniversalTime();
    }

    private static void Validar(TareaDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.SolicitudId, nameof(SolicitudId));
        ReglasRegistro.Identificador(datos.TareaPadreId, nameof(TareaPadreId));
        ReglasRegistro.Identificador(datos.AgenteId, nameof(AgenteId));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Requerir(datos.Prioridad >= 0, "Prioridad debe ser mayor o igual a 0.");
        ReglasRegistro.Texto(datos.Estado, nameof(Estado));
    }
}
