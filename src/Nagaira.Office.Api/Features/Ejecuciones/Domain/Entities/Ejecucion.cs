using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ejecuciones.Domain.Entities;

public sealed class Ejecucion : IRegistro<Guid, EjecucionDatos>
{
    public long Version { get; private set; }
    public int VersionProtocolo { get; private set; }
    public Guid? EntornoEjecucionId { get; private set; }
    public long? VersionEntorno { get; private set; }
    public string? InstanciaEntornoReferencia { get; private set; }

    public Guid? SolicitudId { get; private set; }
    public Guid? ConversacionId { get; private set; }
    public string? Tipo { get; private set; }
    public string? ClaveOperacion { get; private set; }
    public Guid? TokenArrendamiento { get; private set; }
    public DateTimeOffset? ArrendamientoHasta { get; private set; }
    public DateTimeOffset? FechaHoraPausa { get; private set; }

    internal void ConfigurarOrquestacion(Guid? solicitudId, Guid? conversacionId, string? tipo, string? claveOperacion, Guid? tokenArrendamiento, DateTimeOffset? arrendamientoHasta, DateTimeOffset? fechaHoraPausa)
    {
        SolicitudId = solicitudId;
        ConversacionId = conversacionId;
        Tipo = tipo;
        ClaveOperacion = claveOperacion;
        TokenArrendamiento = tokenArrendamiento;
        ArrendamientoHasta = arrendamientoHasta;
        FechaHoraPausa = fechaHoraPausa;
    }

    internal void CerrarIntervencion(string estado, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(ConversacionId.HasValue && Activo,
            "La ejecucion no pertenece a una conversacion activa.");
        ReglasRegistro.Requerir(Estado is "PENDIENTE" or "EN_CURSO" or "PAUSA_SOLICITADA"
            or "PAUSADA" or "ESPERANDO_APROBACION",
            "Una ejecucion terminada no puede cambiar su resultado.");
        ReglasRegistro.Requerir(estado is "COMPLETADA" or "BLOQUEADA" or "FALLIDA" or "CANCELADA",
            "Estado de cierre invalido.");
        Estado = estado;
        FechaHoraFin = ahora;
        TokenArrendamiento = null;
        ArrendamientoHasta = null;
        FechaHoraPausa = null;
    }

    internal void CompletarFechaCierre(DateTimeOffset ahora)
    {
        if (Estado is "COMPLETADA" or "FALLIDA" or "BLOQUEADA" or "INCIERTA" or "CANCELADA"
            && TokenArrendamiento is null)
        {
            FechaHoraFin ??= ahora;
        }
    }

    internal void ConservarEsperaAprobacion()
    {
        ReglasRegistro.Requerir(Estado == "PENDIENTE" && TokenArrendamiento is null,
            "La espera de aprobacion se restaura antes de adquirir un turno.");
        Estado = "ESPERANDO_APROBACION";
        FechaHoraPausa = null;
    }

    private Ejecucion()
    {
    }

    public Guid Id { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid AgenteId { get; private set; }

    public Guid? TareaId { get; private set; }

    public string Estado { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaHoraInicio { get; private set; }

    public string? CheckpointReferencia { get; private set; }

    public DateTimeOffset? FechaHoraReanudacion { get; private set; }

    public DateTimeOffset? FechaHoraFin { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Ejecucion Crear(EjecucionDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Ejecucion
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaHoraInicio = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(EjecucionDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(ConversacionId is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Requerir(OficinaId == datos.OficinaId, "OficinaId no se puede cambiar después de crear el registro.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(ConversacionId is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Activo = false;
    }

    private void Aplicar(EjecucionDatos datos)
    {
        Validar(datos);
        ReglasRegistro.Cronologia(FechaHoraInicio, datos.FechaHoraReanudacion, nameof(FechaHoraReanudacion));
        ReglasRegistro.Cronologia(FechaHoraInicio, datos.FechaHoraFin, nameof(FechaHoraFin));
        ReglasRegistro.Cronologia(datos.FechaHoraReanudacion ?? FechaHoraInicio, datos.FechaHoraFin, nameof(FechaHoraFin));
        OficinaId = datos.OficinaId;
        AgenteId = datos.AgenteId;
        TareaId = datos.TareaId;
        Estado = datos.Estado.Trim();
        CheckpointReferencia = datos.CheckpointReferencia?.Trim();
        FechaHoraReanudacion = datos.FechaHoraReanudacion?.ToUniversalTime();
        FechaHoraFin = datos.FechaHoraFin?.ToUniversalTime();
    }

    private static void Validar(EjecucionDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.AgenteId, nameof(AgenteId));
        ReglasRegistro.Identificador(datos.TareaId, nameof(TareaId));
        ReglasRegistro.Texto(datos.Estado, nameof(Estado));
    }
}
