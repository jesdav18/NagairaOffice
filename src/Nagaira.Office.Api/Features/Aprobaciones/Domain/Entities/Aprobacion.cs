using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Aprobaciones.Domain.Entities;

public sealed class Aprobacion : IRegistro<Guid, AprobacionDatos>
{
    public Guid? ContratoFinalizacionId { get; private set; }

    internal void AsociarContrato(Guid contrato)
    {
        ReglasRegistro.Requerir(Estado == "PENDIENTE" && ArtefactoId.HasValue
            && ContratoFinalizacionId is null, "La aprobacion no admite asociar un contrato.");
        ReglasRegistro.Identificador(contrato, nameof(ContratoFinalizacionId));
        ContratoFinalizacionId = contrato;
    }

    public Guid? InvocacionHerramientaId { get; private set; }
    public string? HashOperacion { get; private set; }
    public DateTimeOffset? FechaVencimiento { get; private set; }
    public DateTimeOffset? FechaConsumo { get; private set; }

    public Guid? SolicitudId { get; private set; }
    public Guid? UsuarioAprobadorId { get; private set; }
    public Guid? ArtefactoId { get; private set; }
    public string? ClaveOperacion { get; private set; }
    public string? ParametrosAccion { get; private set; }

    internal void ConfigurarOrquestacion(Guid? solicitudId, Guid? usuarioAprobadorId, Guid? artefactoId, string? claveOperacion, string? parametrosAccion)
    {
        SolicitudId = solicitudId;
        UsuarioAprobadorId = usuarioAprobadorId;
        ArtefactoId = artefactoId;
        ClaveOperacion = claveOperacion;
        ParametrosAccion = parametrosAccion;
    }

    internal void ResolverOrquestacion(bool aprobar, string motivo, Guid? usuario,
        Guid? agente, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(ClaveOperacion is not null && InvocacionHerramientaId is null,
            "La aprobacion no pertenece a este flujo de revision.");
        ReglasRegistro.Requerir(Estado == "PENDIENTE", "La aprobacion ya fue resuelta.");
        ReglasRegistro.Requerir(usuario.HasValue != agente.HasValue,
            "La decision debe identificar un unico responsable.");
        ReglasRegistro.Requerir(AgenteAprobadorId == agente,
            "La decision no pertenece al revisor asignado.");
        ReglasRegistro.Texto(motivo, nameof(Motivo));
        ReglasRegistro.Cronologia(FechaSolicitud, ahora, nameof(FechaDecision));
        Estado = aprobar ? "APROBADA" : "RECHAZADA";
        Motivo = motivo;
        UsuarioAprobadorId = usuario;
        FechaDecision = ahora.ToUniversalTime();
    }

    internal void CancelarOrquestacion(DateTimeOffset ahora)
    {
        if (Estado != "PENDIENTE")
        {
            return;
        }

        Estado = "CANCELADA";
        FechaDecision = ahora.ToUniversalTime();
    }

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
        ReglasRegistro.Requerir(ClaveOperacion is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro estÃ¡ inactivo.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(ClaveOperacion is null, "Utiliza las operaciones del flujo para preservar su historial.");
        ReglasRegistro.Requerir(Disponible, "El registro estÃ¡ inactivo.");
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
        ReglasRegistro.Requerir(datos.TareaId is not null || datos.EjecucionId is not null, "La aprobaciÃ³n requiere tarea o ejecuciÃ³n.");
    }

    internal void VincularHerramienta(Guid invocacion, string hash, DateTimeOffset vencimiento)
    {
        InvocacionHerramientaId = invocacion;
        HashOperacion = hash;
        FechaVencimiento = vencimiento;
        ClaveOperacion = "herramienta:" + invocacion;
    }

    internal void DecidirHerramienta(Guid usuario, bool aprobar, DateTimeOffset ahora, string? motivo)
    {
        ReglasRegistro.Requerir(InvocacionHerramientaId.HasValue && Estado == "PENDIENTE"
            && FechaVencimiento > ahora, "La aprobacion no esta pendiente o vencio.");
        Estado = aprobar ? "APROBADA" : "RECHAZADA";
        UsuarioAprobadorId = usuario;
        Motivo = motivo;
        FechaDecision = ahora;
    }

    internal void ConsumirHerramienta(string hash, DateTimeOffset ahora)
    {
        ReglasRegistro.Requerir(Estado == "APROBADA" && HashOperacion == hash
            && FechaConsumo is null && FechaVencimiento > ahora, "La aprobacion no autoriza esta operacion.");
        FechaConsumo = ahora;
    }

}
