using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Aprobaciones.Domain.Entities;

public sealed class Aprobacion : IRegistro<Guid, AprobacionDatos>
{
    private Aprobacion()
    {
    }

    public Guid Id { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid? TareaId { get; private set; }

    public Guid? EjecucionId { get; private set; }

    public Guid AgenteSolicitanteId { get; private set; }

    public Guid? AgenteAprobadorId { get; private set; }

    public string Accion { get; private set; } = string.Empty;

    public string? Motivo { get; private set; }

    public string Estado { get; private set; } = string.Empty;

    public DateTimeOffset FechaSolicitud { get; private set; }

    public DateTimeOffset? FechaDecision { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => true;

    public bool BajaLogica => false;

    public static Aprobacion Crear(AprobacionDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Aprobacion
        {
            Id = Guid.NewGuid(),
            FechaSolicitud = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(AprobacionDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
    }

    private void Aplicar(AprobacionDatos datos)
    {
        Validar(datos);
        ReglasRegistro.Cronologia(FechaSolicitud, datos.FechaDecision, nameof(FechaDecision));
        OficinaId = datos.OficinaId;
        TareaId = datos.TareaId;
        EjecucionId = datos.EjecucionId;
        AgenteSolicitanteId = datos.AgenteSolicitanteId;
        AgenteAprobadorId = datos.AgenteAprobadorId;
        Accion = datos.Accion.Trim();
        Motivo = datos.Motivo?.Trim();
        Estado = datos.Estado.Trim();
        FechaDecision = datos.FechaDecision?.ToUniversalTime();
    }

    private static void Validar(AprobacionDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.TareaId, nameof(TareaId));
        ReglasRegistro.Identificador(datos.EjecucionId, nameof(EjecucionId));
        ReglasRegistro.Identificador(datos.AgenteSolicitanteId, nameof(AgenteSolicitanteId));
        ReglasRegistro.Identificador(datos.AgenteAprobadorId, nameof(AgenteAprobadorId));
        ReglasRegistro.Texto(datos.Accion, nameof(Accion));
        ReglasRegistro.Texto(datos.Estado, nameof(Estado));
        ReglasRegistro.Requerir(datos.TareaId is not null || datos.EjecucionId is not null, "La aprobación requiere tarea o ejecución.");
    }
}
