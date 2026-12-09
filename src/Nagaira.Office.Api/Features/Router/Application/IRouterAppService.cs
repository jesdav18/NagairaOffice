using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Application;

public sealed record SincronizarModelosDto(Guid OficinaId, Guid CredencialId);

public sealed record EjecutarRouterDto(
    Guid OficinaId,
    Guid EjecucionId,
    string Texto,
    int MaxTokensSalida,
    IReadOnlyList<string> Capacidades,
    IReadOnlyList<Guid> Credenciales);

public sealed record ResultadoRouter(
    bool Exito,
    Guid? LlamadaId,
    Guid? ModeloId,
    string? Texto,
    string? ErrorCodigo,
    int Intentos)
{
    public ResultadoGeneracion? ResultadoGeneracion { get; init; }
    public bool RechazoConfirmado { get; init; }
    public string? ErrorDetalle { get; init; }
}

public interface IRouterAppService
{
    Task<ResultadoRouter> EjecutarAsync(SolicitudRouter solicitud, CancellationToken cancellationToken);
    Task<ResultadoRouter> EjecutarAsync(EjecutarRouterDto solicitud, CancellationToken cancellationToken);

    Task<int> SincronizarAsync(SincronizarModelosDto solicitud, CancellationToken cancellationToken);
}
