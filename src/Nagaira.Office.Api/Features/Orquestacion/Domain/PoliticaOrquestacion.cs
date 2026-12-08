using Nagaira.Office.Features.Shared.Domain;
namespace Nagaira.Office.Features.Orquestacion.Domain;

public sealed class PoliticaOrquestacion
{
    public Guid Id { get; set; }
    public string Codigo { get; set; } = "";
    public int Version { get; set; }
    public string Nombre { get; set; } = "";
    public bool Activo { get; set; }
    public DateTimeOffset FechaCreacion { get; set; }
    public int MaxDelegaciones { get; set; }
    public int MaxLlamadasPorSolicitud { get; set; }
    public int MaxTokensSalidaPorLlamada { get; set; }
    public long MaxTokensTotalesPorSolicitud { get; set; }
    public decimal PresupuestoMaximoPorSolicitud { get; set; }
    public string MonedaPresupuesto { get; set; } = "";
    public int TiempoMaximoProcesamientoSegundos { get; set; }
    public int MaxEjecucionesConcurrentesPorSolicitud { get; set; }
    public int MaxEjecucionesConcurrentesPorOficina { get; set; }
    public int MaxCorreccionesPorTarea { get; set; }
    public string ModoAceptacionTareas { get; set; } = "USUARIO";
    public string ModoAceptacionSolicitud { get; set; } = "USUARIO";
    public bool ExigirRevisorDistinto { get; set; } = true;

    public int? MaxCiclosPorEjecucion { get; set; }
    public int? MaxInvocacionesPorSolicitud { get; set; }
    public int? MaxReintentosSeguros { get; set; }
    public int? MaxHerramientasConcurrentes { get; set; }
    public int? MaxTokensContexto { get; set; }

    public void Validar()
    {
        ReglasRegistro.Requerir(MaxCiclosPorEjecucion is null or > 0 && MaxInvocacionesPorSolicitud is null or > 0
            && MaxReintentosSeguros is null or >= 0 && MaxHerramientasConcurrentes is null or > 0
            && MaxTokensContexto is null or > 0, "Limites de herramientas invalidos.");
        ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(Codigo) && !string.IsNullOrWhiteSpace(Nombre), "Identifica la politica.");
        ReglasRegistro.Requerir(MaxDelegaciones > 0 && MaxLlamadasPorSolicitud > 0 && MaxTokensSalidaPorLlamada > 0 && MaxTokensTotalesPorSolicitud >= MaxTokensSalidaPorLlamada, "Limites de llamadas y tokens invalidos.");
        ReglasRegistro.Requerir(PresupuestoMaximoPorSolicitud > 0 && MonedaPresupuesto.Length == 3 && MonedaPresupuesto.All(char.IsAsciiLetterUpper), "Define presupuesto y moneda ISO en mayusculas.");
        ReglasRegistro.Requerir(TiempoMaximoProcesamientoSegundos > 0 && MaxEjecucionesConcurrentesPorSolicitud > 0 && MaxEjecucionesConcurrentesPorOficina > 0 && MaxCorreccionesPorTarea >= 0, "Limites operativos invalidos.");
        ReglasRegistro.Requerir(ModoAceptacionTareas is "AGENTE" or "USUARIO" && ModoAceptacionSolicitud is "AGENTE" or "USUARIO", "Modo de aceptacion invalido.");
    }
}

public sealed class SolicitudAgente
{
    public Guid SolicitudId { get; set; }
    public Guid AgenteId { get; set; }
    public string Funcion { get; set; } = "";
    public string NombreAlInicio { get; set; } = "";
    public string InstruccionesAlInicio { get; set; } = "";
    public DateTimeOffset FechaIncorporacion { get; set; }
    public Guid? MensajeIncorporacionId { get; set; }
    public string EstadoParticipacion { get; set; } = "ACTIVA";
}
