using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Application;

public sealed record PeticionExterna(Guid OficinaId, Guid? CredencialId, ConfiguracionExterna Conexion,
    Uri Destino, string Metodo, string? Cuerpo, IReadOnlyDictionary<string, string> Cabeceras,
    long MaxBytes, string? IdRespuesta = null, long? VersionCredencial = null);
public sealed record RespuestaExterna(int Estado, string Contenido, string? Sesion);
public sealed record OperacionDescubierta(string Codigo, string Nombre, string Descripcion,
    string EsquemaEntrada, string EsquemaSalida, string ConfiguracionOperacion, string? Incompatibilidad = null);
public interface ITransporteExterno
{
    Task<RespuestaExterna> EnviarAsync(PeticionExterna peticion, CancellationToken ct);
}
public interface ICredencialExterna
{
    Task<string?> ResolverAsync(PeticionExterna peticion, CancellationToken ct);
}
public interface IDescubrimientoRepository
{
    Task<ConexionHerramienta> ObtenerAsync(Guid oficina, Guid conexion, CancellationToken ct);
    Task RegistrarAsync(Guid oficina, Guid conexion, long revision, bool exito, CancellationToken ct);
}
