using Nagaira.Office.Features.Modelos.Domain;

namespace Nagaira.Office.Features.Router.Domain;

public sealed record SolicitudRouter(
    Guid OficinaId,
    Guid EjecucionId,
    string Texto,
    int MaxTokensSalida,
    IReadOnlyList<string> Capacidades,
    IReadOnlyList<Guid> Credenciales,
    string? Instrucciones = null, IReadOnlyList<MensajeContexto>? Mensajes = null, int? LimiteIntentos = null, Guid? TokenProcesamiento = null, string? ClaveOperacion = null, bool RequiereObjetoJson = false)
{
    public AdaptacionGeneracion? Adaptacion { get; init; }
    public IReadOnlyList<FuncionModelo> Funciones { get; init; } = [];
    public ConfiguracionRuntimeModelo? ConfiguracionRuntime { get; init; }
}

public sealed record FuncionModelo(string Nombre, string Descripcion, System.Text.Json.JsonElement Esquema);

public sealed record LlamadaFuncionModelo(string Nombre, string Argumentos, string? Identificador);

public sealed record PoliticaRouter(Guid Id, string Estrategia, bool PermitirFallback, int IntentosMaximos);

public sealed record CredencialRouter(Guid Id, Guid OficinaId, Guid ProveedorId, string Referencia);

public sealed record CandidatoModelo(
    Guid Id,
    Guid ProveedorId,
    string ProveedorCodigo,
    string UrlBase,
    string Identificador,
    bool Activo,
    bool Autorizado,
    int Prioridad,
    bool Predeterminado,
    IReadOnlySet<string> Capacidades,
    int? MaxTokensSalida,
    decimal? Calidad,
    decimal? PrecioEntrada,
    decimal? PrecioSalida,
    string? Moneda,
    long? UnidadPrecioTokens,
    CredencialRouter Credencial, long? VentanaContexto = null)
{
    public ConfiguracionRuntimeModelo? ConfiguracionRuntime { get; init; }
    public string OrigenConfiguracionRuntime { get; init; } = "MODELO";
    public decimal? MultiplicadorCacheLectura { get; init; }
    public decimal? MultiplicadorCacheEscritura { get; init; }
    public long? MaxEntradaTarifa { get; init; }
    public decimal CotaMultiplicadorEntrada => Math.Max(1m, Math.Max(MultiplicadorCacheLectura ?? 1m, MultiplicadorCacheEscritura ?? 1m));
}

public sealed record ContextoRouter(
    Guid OficinaId,
    Guid EjecucionId,
    PoliticaRouter? PoliticaAgente,
    PoliticaRouter? PoliticaOficina,
    IReadOnlyList<CandidatoModelo> Modelos, string? Instrucciones = null)
{
    public IReadOnlyList<IntentoPersistido> Intentos { get; init; } = [];
}

public sealed record IntentoPersistido(Guid LlamadaId, Guid ModeloId, int Numero,
    string? Texto, ResultadoGeneracion Resultado, bool ReintentableSeguro, Guid? CredencialId = null)
{
    public int? MaxTokensSalida { get; init; }
    public AdaptacionGeneracion? Adaptacion { get; init; }
}

public sealed record MensajeContexto(string Rol, string Texto);

public sealed record PeticionProveedor(string Modelo, string Texto, int MaxTokensSalida, string? Instrucciones = null, IReadOnlyList<MensajeContexto>? Mensajes = null)
{
    public bool ObjetoJson { get; init; }
    public IReadOnlyList<FuncionModelo> Funciones { get; init; } = [];
    public IReadOnlyList<MensajeContexto> Historial => Mensajes ?? [new("user", Texto)];
}

public sealed record RespuestaProveedor(
    string Texto,
    long? TokensEntrada,
    long? TokensSalida,
    bool TarifaSimple = true,
    bool Completa = true)
{
    public IReadOnlyList<LlamadaFuncionModelo> FuncionesInvocadas { get; init; } = [];
    public long? TokensCacheLectura { get; init; }
    public long? TokensCacheEscritura { get; init; }
    public string? UsoOriginal { get; init; }
    public string? MetadatosRespuesta { get; init; }
    public string? Identificador { get; init; }
    public bool Finalizada { get; init; } = true;
    public bool FalloRecuperable { get; init; }
    public bool LimiteSalidaAlcanzado { get; init; }
    public string? MotivoFinalizacion { get; init; }
}

public sealed record ModeloDescubierto(
    string Identificador,
    string Nombre,
    string? Descripcion,
    long? VentanaContexto,
    int? MaxTokensSalida,
    IReadOnlySet<string>? Capacidades);

public sealed record ConexionProveedor(string Codigo, string UrlBase, CredencialRouter Credencial, long? VentanaContexto = null)
{
    public decimal? MultiplicadorCacheLectura { get; init; }
    public decimal? MultiplicadorCacheEscritura { get; init; }
    public long? MaxEntradaTarifa { get; init; }
    public decimal CotaMultiplicadorEntrada => Math.Max(1m, Math.Max(MultiplicadorCacheLectura ?? 1m, MultiplicadorCacheEscritura ?? 1m));
}

public sealed record ConsumoRouter(long? Entrada, long? Salida, decimal? Costo)
{
    public bool ReintentableSeguro { get; init; }
    public string? TextoRespuesta { get; init; }
    public ResultadoGeneracion? ResultadoGeneracion { get; init; }
    public string? Auditoria { get; init; }
    public string? IdentificadorProveedor { get; init; }
}

public sealed class Secreto(string valor)
{
    public string Leer() => valor;

    public override string ToString() => "[SECRETO]";
}

public sealed class FalloProveedor(string codigo, bool reintentableSeguro = false) : Exception(codigo)
{
    public string Codigo { get; } = codigo;
    public bool RechazoConfirmado { get; init; }
    public bool RequiereCredencialAlternativa { get; init; }
    public bool RequiereModeloAlternativo { get; init; }
    public string? Detalle { get; init; }
    public string? IdentificadorProveedor { get; init; }

    public bool ReintentableSeguro { get; } = reintentableSeguro;
}

public interface IAlmacenSecretos
{
    Task<Secreto> ResolverAsync(CredencialRouter credencial, Guid oficinaId, CancellationToken cancellationToken);
}

public interface IProveedorIa
{
    string Codigo { get; }
    bool AdmiteFunciones => false;
    bool AdmiteObjetoJson => false;

    Task<RespuestaProveedor> EnviarAsync(ConexionProveedor conexion, Secreto secreto, PeticionProveedor peticion, CancellationToken cancellationToken);

    Task<IReadOnlyList<ModeloDescubierto>> DescubrirAsync(ConexionProveedor conexion, Secreto secreto, CancellationToken cancellationToken);
}

public interface IRouterRepository
{
    Task<ContextoRouter> CargarAsync(SolicitudRouter solicitud, CancellationToken cancellationToken);

    Task<Guid> IniciarAsync(SolicitudRouter solicitud, PoliticaRouter politica, CandidatoModelo modelo, int intento, CancellationToken cancellationToken);

    Task FinalizarAsync(Guid llamadaId, string estado, string? error, ConsumoRouter consumo, CancellationToken cancellationToken);

    Task<ConexionProveedor> ObtenerConexionAsync(Guid oficinaId, Guid credencialId, CancellationToken cancellationToken);

    Task<int> SincronizarAsync(ConexionProveedor conexion, IReadOnlyList<ModeloDescubierto> modelos, CancellationToken cancellationToken);
}
