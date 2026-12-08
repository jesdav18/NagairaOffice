using System.Text.Json;
using System.Text.Json.Serialization;
using Nagaira.Office.Features.EntornosEjecucion.Domain;

namespace Nagaira.Office.Features.EjecucionAislada.Domain;

public sealed class DockerWorkerOptions
{
    public PerfilEntornoDocker[] Perfiles { get; set; } = [];
    public string Ejecutable { get; set; } = string.Empty;
    public string Contexto { get; set; } = string.Empty;
    public string DirectorioSnapshots { get; set; } = string.Empty;
    public string[] ImagenesAutorizadas { get; set; } = [];
    public int MaxSnapshotBytes { get; set; }
    public int MaxArchivos { get; set; }
    public long MaxAlmacenamientoBytes { get; set; }
    public int TiempoLimpiezaSegundos { get; set; }
}

public sealed class PerfilEntornoDocker
{
    public string Id { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public EntornoEjecucionDatos Datos { get; set; } = new(
        string.Empty, string.Empty, string.Empty, string.Empty, null,
        0, 0, 0, 0, 0, string.Empty, string.Empty, string.Empty,
        string.Empty, string.Empty, 0);
}

public sealed record ConfiguracionDocker(string Imagen, int MaxSolicitudesGit = 0, int MaxBytesGit = 0);
public sealed record RedDocker(string Modo);
public sealed record ArchivosDocker(string Raiz);
public sealed record OperacionesDocker(string[] Acciones, string[] Comandos);
public sealed record OperacionDocker(string Operacion, decimal CostoMaximo, string Moneda);
public sealed record ParametrosDocker(Guid RecursoId, string? Ruta = null, string? Contenido = null,
    string[]? Argumentos = null, string? Directorio = null, Guid? RepositorioId = null, string? Rama = null);
public sealed record PlanDocker(Guid Oficina, Guid Ejecucion, Guid EntornoId,
    EntornoEjecucionDatos Entorno, ConfiguracionDocker Configuracion, OperacionDocker Operacion,
    OperacionesDocker Permisos, ParametrosDocker Parametros, Dictionary<string, string> Variables,
    IReadOnlyList<EspacioDocker> Espacios, int MaxSalida, int MaxSnapshot, int MaxArchivos)
{
    public IReadOnlyList<RepositorioGit> Repositorios { get; init; } = [];
}
public sealed record EspacioDocker(Guid Id, bool Escritura, string Persistencia);
public sealed record ResultadoDocker(string Resultado, Dictionary<Guid, string> Snapshots);

public static class JsonDocker
{
    public static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public static T Leer<T>(string json) => JsonSerializer.Deserialize<T>(json, Opciones)
        ?? throw new InvalidOperationException("Configuracion Docker vacia.");
}

public sealed record RepositorioGit(Guid Id, string Url, Guid? CredencialId, long? VersionCredencial, string? UsuarioToken, bool Escritura);
public sealed record ConfiguracionRepositorio(string Protocolo, string? UsuarioToken);
public sealed record PeticionGit(Guid RepositorioId, string Metodo, string Ruta, string Cuerpo);
public sealed record RespuestaGit(int Estado, string TipoContenido, string Cuerpo);
