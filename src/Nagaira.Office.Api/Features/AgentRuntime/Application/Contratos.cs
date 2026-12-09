using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Features.AgentRuntime.Application;

public sealed record PasoRuntime(Guid OficinaId, Guid EjecucionId, Guid Token, int Ciclo,
    int MaxCorrecciones, int Correcciones, SolicitudRouter? Solicitud, string? Respuesta, double SegundosRestantes)
{
    public bool LimiteProcesamientoAlcanzado { get; init; }
    public string? EntradaPersistida { get; init; }
    public ResultadoGeneracion? ResultadoGeneracion { get; init; }
}

public interface IRuntimeRepository
{
    Task<PasoRuntime?> CargarPasoAsync(Guid ejecucion, Guid token, IReadOnlyCollection<string> adaptadores, CancellationToken ct);
    Task GuardarRespuestaAsync(PasoRuntime paso, string respuesta, CancellationToken ct);
    Task ObservarAsync(PasoRuntime paso, string tipo, string texto, Guid? invocacion, CancellationToken ct);
    Task ConsultarContextoAsync(PasoRuntime paso,
        Nagaira.Office.Features.AgentRuntime.Domain.ConsultaContexto consulta, CancellationToken ct);
    Task ResultadoAsync(PasoRuntime paso, InvocacionHerramienta invocacion, CancellationToken ct);
    Task EsperarCapacidadAsync(PasoRuntime paso, string motivo, CancellationToken ct);
    Task EsperarAsync(PasoRuntime paso, Guid invocacion, CancellationToken ct);
    Task FinalizarAsync(PasoRuntime paso, CancellationToken ct);
    Task BloquearAsync(PasoRuntime paso, string motivo, bool incierto, CancellationToken ct);
}
