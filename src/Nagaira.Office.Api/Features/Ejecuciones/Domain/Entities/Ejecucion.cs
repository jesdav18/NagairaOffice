using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ejecuciones.Domain.Entities;

public sealed class Ejecucion : IRegistro<Guid, EjecucionDatos>
{
    public Guid? SesionId { get; private set; }

    internal void AsociarSesion(Guid sesion)
    {
        ReglasRegistro.Identificador(sesion, nameof(SesionId));
        ReglasRegistro.Requerir(Estado == "EN_CURSO" && TokenArrendamiento.HasValue,
            "La sesion solo se asocia durante un turno adquirido.");
        SesionId = sesion;
    }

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
        if (Estado == estado)
        {
            return;
        }

        ReglasRegistro.Requerir(Estado is "PENDIENTE" or "EN_CURSO" or "PAUSA_SOLICITADA"
            or "PAUSADA" or "ESPERANDO_APROBACION",
            "Una ejecucion terminada no puede cambiar su resultado.");
        ReglasRegistro.Requerir(estado is "COMPLETADA" or "BLOQUEADA" or "FALLIDA" or "INCIERTA" or "CANCELADA",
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

    internal void RecuperarIntervencion(Guid token, string estado, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(TokenArrendamiento == token && token != Guid.Empty,
            "La recuperacion no pertenece al propietario actual.");
        ReglasRegistro.Requerir(Estado is "EN_CURSO" or "PAUSA_SOLICITADA" or "CANCELADA",
            "La intervencion ya no admite recuperacion.");
        if (Estado == "CANCELADA")
        {
            estado = "CANCELADA";
        }

        ReglasRegistro.Requerir(estado is "PENDIENTE" or "PAUSADA" or "CANCELADA"
            or "COMPLETADA" or "BLOQUEADA" or "INCIERTA" or "ESPERANDO_APROBACION",
            "Estado de recuperacion invalido.");
        Estado = estado;
        TokenArrendamiento = null;
        ArrendamientoHasta = null;
        FechaHoraPausa = estado == "PAUSADA" ? ahora : null;
        CompletarFechaCierre(ahora);
    }

    internal void ReconciliarResultadoConfirmado(string evidencia, bool pausada, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(Estado == "INCIERTA" && TokenArrendamiento is null,
            "Solo una ejecucion incierta sin propietario puede conciliarse.");
        ReglasRegistro.Texto(evidencia, nameof(evidencia));
        Estado = pausada ? "PAUSADA" : "PENDIENTE";
        FechaHoraFin = null;
        FechaHoraPausa = pausada ? ahora : null;
        Version++;
    }

    internal void ProgramarReintentoSeguro(Guid invocacion, bool pausada, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(Estado is "INCIERTA" or "BLOQUEADA"
            && TokenArrendamiento is null, "La intervencion no admite reintento seguro.");
        Estado = pausada ? "PAUSADA" : "PENDIENTE";
        CheckpointReferencia = "reintento-herramienta:" + invocacion;
        FechaHoraFin = null;
        FechaHoraPausa = pausada ? ahora : null;
        Version = checked(Version + 1);
    }

    internal void AplicarControl(string accion, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(ConversacionId.HasValue && Activo,
            "La ejecucion no pertenece al flujo de orquestacion.");
        if (Estado is "COMPLETADA" or "FALLIDA" or "BLOQUEADA" or "INCIERTA" or "CANCELADA")
        {
            return;
        }

        if (accion == "pausar")
        {
            if (Estado == "EN_CURSO")
            {
                Estado = "PAUSA_SOLICITADA";
            }
            else if (Estado is "PENDIENTE" or "ESPERANDO_APROBACION")
            {
                Estado = "PAUSADA";
            }

            FechaHoraPausa = ahora;
        }
        else if (accion == "reanudar")
        {
            if (Estado == "PAUSA_SOLICITADA" && TokenArrendamiento.HasValue)
            {
                Estado = "EN_CURSO";
            }
            else if (Estado == "PAUSADA")
            {
                ReglasRegistro.Requerir(TokenArrendamiento is null,
                    "El propietario anterior debe confirmar la pausa.");
                Estado = "PENDIENTE";
                FechaHoraReanudacion = ahora;
            }

            FechaHoraPausa = null;
        }
        else
        {
            ReglasRegistro.Requerir(accion == "cancelar", "Control de ejecucion desconocido.");
            Estado = "CANCELADA";
            CompletarFechaCierre(ahora);
        }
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
