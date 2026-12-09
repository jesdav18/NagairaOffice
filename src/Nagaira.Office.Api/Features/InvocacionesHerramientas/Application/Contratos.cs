using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Application;

public sealed record SolicitarHerramienta(Guid EjecucionId, Guid AccionId, Guid? EntornoId,
    string ClaveIdempotencia, string Parametros, IReadOnlyList<RecursoInvocado> Recursos)
{
    internal Guid? TokenProcesamiento { get; init; }
}
public sealed record RecursoAutorizado(RecursoTrabajo Recurso, RecursoInvocado Uso, AutorizacionHerramienta Autorizacion);
public sealed record ContextoHerramienta(Guid OficinaId, Guid AgenteId, AccionHerramienta Accion,
    string Parametros, IReadOnlyList<RecursoAutorizado> Recursos, string Adaptador,
    string Configuracion, string Hash, string Nivel, string Evidencia);
public sealed record TurnoHerramienta(InvocacionHerramienta Invocacion, ContextoHerramienta? Contexto, Guid? Token);
public sealed record ResultadoHerramienta(string Json, decimal Costo, string? IdentificadorExterno = null,
    ResultadoFuncional Resultado = ResultadoFuncional.Exito, string? ErrorCodigo = null, string? Motivo = null);
public sealed record CotizacionHerramienta(decimal CotaCosto, string Moneda);

public interface IAdaptadorHerramienta
{
    string Codigo { get; }
    bool PermiteRepetirLectura => false;
    CotizacionHerramienta Validar(ContextoHerramienta contexto, string moneda);
    Task<ResultadoHerramienta> EjecutarAsync(ContextoHerramienta contexto, string claveIdempotencia, CancellationToken ct);
}

public interface IInvocacionHerramientaRepository
{
    Task<TurnoHerramienta> PrepararAsync(Guid oficina, SolicitarHerramienta solicitud,
        IReadOnlyDictionary<string, IAdaptadorHerramienta> adaptadores, CancellationToken ct);
    Task<InvocacionHerramienta> FinalizarAsync(Guid oficina, Guid id, Guid token,
        ResultadoHerramienta? resultado, string? error, CancellationToken ct);
    Task DecidirAsync(Guid oficina, Guid id, Guid usuario, bool aprobar, CancellationToken ct, string? motivo = null);
    Task<IReadOnlyList<InvocacionHerramienta>> ListarAsync(Guid oficina, Guid ejecucion, CancellationToken ct);
    Task<SolicitarHerramienta> ReintentarAsync(Guid oficina, Guid id,
        IReadOnlyDictionary<string, IAdaptadorHerramienta> adaptadores, CancellationToken ct);
    Task RecuperarAsync(Guid oficina, CancellationToken ct);
}
