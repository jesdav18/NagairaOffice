using System.Collections.Immutable;
using System.Text.Json;
using System.Text.Json.Serialization;
using Nagaira.Office.Features.Ambiente.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public sealed record EntornoAmbientalActual(Guid OficinaId, Guid AparienciaId, Guid RevisionId,
    long VersionConfiguracion, string EscenaJson, string Huella, ConfiguracionRuntimeAmbiental Configuracion,
    ImmutableArray<EstadoAgente> Agentes, ImmutableDictionary<Guid, Guid> Puestos);
public sealed record ContextoComandoAmbientalDto(Guid RevisionId, [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] long VersionConfiguracion,
    Guid? SesionId, Guid? Generacion, long IntervaloSondeoMilisegundos,
    long HistorialCuadrosMilisegundos, int MaxCuadrosRetenidos, long IntervaloPublicacionMilisegundos, ConfiguracionReproduccionAmbiental? Reproduccion);
public sealed record EnviarComandoAmbientalDto(Guid ClaveIdempotencia, OperacionAmbiental Operacion,
    Guid RevisionId, [property: JsonNumberHandling(JsonNumberHandling.AllowReadingFromString)] long VersionConfiguracion, Guid? SesionId, Guid? Generacion, JsonElement Parametros);
public sealed record EstadoComandoAmbientalDto(Guid Id, Guid ClaveIdempotencia, string Estado,
    string? ErrorCodigo, string? ErrorDetalle, JsonElement? Resultado, bool DetalleDepurado);
public sealed record CuadrosAmbientalesDto(string Estado, bool RequiereResincronizacion,
    ImmutableArray<PublicacionAmbiental> Cuadros, string? Motivo, string EstadoAnfitrion, bool PermiteReproduccion);

public interface IEntornoAmbientalRepository
{
    Task<EntornoAmbientalActual> LeerAsync(Guid oficina, CancellationToken ct);
    Task<EntornoAmbientalActual> LeerContextoAsync(Guid oficina, CancellationToken ct) => LeerAsync(oficina, ct);
    Task<ImmutableArray<Guid>> OficinasPendientesAsync(CancellationToken ct);
    Task ExigirCortePreparadoAsync(CancellationToken ct);
}

public interface IAnfitrionAmbiental
{
    bool Habilitado { get; }
    bool Preparado { get; }
    void Despertar(Guid oficina);
    void ReintentarPreparacion();
    CuadrosAmbientalesDto Consultar(Guid oficina, CursorAmbiental? cursor);
    void ValidarCapacidad(ConfiguracionAnfitrionAmbiental configuracion);
}

public interface IRuntimeAmbientalAppService
{
    bool Habilitado { get; }
    Task<ContextoComandoAmbientalDto> ContextoAsync(Guid oficina, CancellationToken ct);
    Task<CuadrosAmbientalesDto> CuadrosAsync(Guid oficina, CursorAmbiental? cursor, CancellationToken ct);
    Task<EstadoComandoAmbientalDto> EnviarAsync(Guid oficina, Guid usuario, EnviarComandoAmbientalDto datos, CancellationToken ct);
    Task<EstadoComandoAmbientalDto> ComandoAsync(Guid oficina, Guid clave, CancellationToken ct);
}

public interface ICuadrosAmbientalesEnMemoria
{
    void Publicar(PublicacionAmbiental cuadro);
    LecturaAmbiental Leer(CursorAmbiental? cursor);
}
