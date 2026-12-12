using System.Collections.Immutable;
using System.Text.Json.Serialization;
using Nagaira.Office.Features.Ambiente.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public enum EstadoOficinaEnAnfitrion
{
    Cargando,
    Preparada,
    Simulando,
    Persistiendo,
    Recuperando,
    SuspendidaPorPersistencia,
    Degradada,
    Cerrando,
    Cerrada
}

public sealed record ReservaAmbientalDurable(Guid Id, Guid ActorId, Guid InstanciaObjetoId,
    string Grupo, int Plaza, DateTimeOffset VenceEn, Guid VersionConcurrencia);
public sealed record ActorAmbientalDurable(Guid Id, Guid InstanciaPersonajeId, Guid? AgenteId, string EstadoJson);
public sealed record CheckpointAmbientalDurable(IdentidadSesionAmbiental Identidad,
    MarcaCheckpointAmbiental Marca, ImmutableArray<ActorAmbientalDurable> Actores,
    ImmutableArray<ReservaAmbientalDurable> Reservas, DateTimeOffset? UltimaObservacion,
    DateTimeOffset? FechaCierre, string? MotivoCierre);
public sealed record CursorAmbiental(Guid Generacion, [property: JsonNumberHandling(JsonNumberHandling.WriteAsString)] long Secuencia);
public sealed record PublicacionAmbiental(CursorAmbiental Cursor, DateTimeOffset InstanteSimulacion, string CuadroJson);
public sealed record LecturaAmbiental(bool RequiereResincronizacion, ImmutableArray<PublicacionAmbiental> Cuadros);
public sealed record ResolucionComandoAmbiental(Guid ComandoId, string? ErrorCodigo, string? ErrorDetalle, string? ResultadoJson);
public sealed record EscrituraCheckpointAmbiental(long VersionEsperada, CheckpointAmbientalDurable Checkpoint,
    ImmutableArray<ResolucionComandoAmbiental> Resoluciones, TimeSpan RetencionDetalle, string HuellaEntorno);
public sealed record ConfirmacionCheckpointAmbiental(Guid SesionId, long Version, ImmutableArray<Guid> ComandosConfirmados);

public interface ICheckpointAmbientalRepository
{
    Task<CheckpointAmbientalDurable?> CargarAsync(Guid oficina, CancellationToken ct);
    Task<ConfirmacionCheckpointAmbiental> ConfirmarAtomicoAsync(EscrituraCheckpointAmbiental escritura, CancellationToken ct);
    Task<ConfirmacionCheckpointAmbiental?> ConsultarConfirmacionAsync(Guid oficina, Guid sesion,
        long version, Guid generacion, ImmutableArray<Guid> comandos, CancellationToken ct);
}

public interface IComandosAmbientalesRepository
{
    Task<ComandoAmbiental> AdmitirIdempotenteAsync(ComandoAmbiental comando, CancellationToken ct);
    Task<ComandoAmbiental?> BuscarAsync(Guid oficina, Guid claveIdempotencia, CancellationToken ct);
    Task<ImmutableArray<ComandoAmbiental>> PendientesOrdenadosAsync(Guid oficina, CancellationToken ct);
    Task RechazarAsync(Guid oficina, ImmutableArray<Guid> comandos, string causa, string? detalle, TimeSpan retencion, DateTimeOffset ahora, CancellationToken ct);
    Task<int> DepurarDetallesVencidosAsync(DateTimeOffset ahora, int tamanoLote, CancellationToken ct);
}

public interface IObservadorEstadoAgentesAmbiental
{
    Task<ImmutableArray<EstadoAgente>> LeerAsync(Guid oficina, CancellationToken ct);
}

public interface IPlanificadorAmbiental
{
    Task EjecutarPasoAsync(Guid oficina, DateTimeOffset instante, CancellationToken ct);
    Task CerrarAsync(Guid oficina, string motivo, CancellationToken ct);
}

public interface IPropiedadOficinaAmbiental : IAsyncDisposable
{
    Task EjecutarAsync(Func<CancellationToken, Task> paso, CancellationToken ct);
}
