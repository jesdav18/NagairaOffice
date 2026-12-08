using System.Text;
using System.Text.RegularExpressions;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.CapacidadesConfiguracion.Application;

public sealed record ProbarAccesoRepositorio(string Url, Guid? CredencialId, string? UsuarioToken);
public sealed record ResultadoAccesoRepositorio(bool Exito, string Mensaje, int? EstadoHttp = null);

public sealed class AccesoRepositorioAppService(IAccesoCatalogo acceso, ITransporteBinario transporte)
{
    public async Task<ResultadoAccesoRepositorio> ProbarAsync(Guid oficina, ProbarAccesoRepositorio datos, CancellationToken ct)
    {
        await acceso.ExigirAsync(oficina, true, ct);
        var uri = RedExterna.Destino(datos.Url);
        ReglasRegistro.Requerir(uri.Host == "github.com" && uri.IsDefaultPort
            && Regex.IsMatch(uri.AbsolutePath, "^/[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+/?$"),
            "Indica un repositorio de GitHub: https://github.com/organizacion/repositorio.");
        ReglasRegistro.Requerir(datos.CredencialId != Guid.Empty, "Credencial invalida.");
        var ruta = uri.AbsolutePath.TrimEnd('/');
        if (!ruta.EndsWith(".git", StringComparison.Ordinal)) ruta += ".git";
        var conexion = new ConfiguracionExterna("https://github.com", datos.CredencialId.HasValue ? "BEARER" : "NINGUNA", null, 20, 4194304, 1);
        var peticion = new PeticionExterna(oficina, datos.CredencialId, conexion,
            new Uri("https://github.com" + ruta + "/info/refs?service=git-upload-pack"), "GET", null,
            new Dictionary<string, string> { ["Accept"] = "application/x-git-upload-pack-advertisement" }, 4194304);
        try
        {
            var respuesta = await transporte.EnviarAsync(peticion, null, "application/x-git-upload-pack-request", datos.UsuarioToken, ct);
            var anuncio = Encoding.UTF8.GetBytes("001e# service=git-upload-pack\n");
            if (respuesta.Estado != 200 || !respuesta.Contenido.AsSpan().StartsWith(anuncio))
                return new(false, "GitHub no devolvio una respuesta Git valida. No se confirmo el acceso de lectura.", respuesta.Estado);
            return new(true, "Acceso de lectura verificado. Esta prueba no verifica permisos de escritura.", 200);
        }
        catch (HttpRequestException ex)
        {
            var mensaje = ex.StatusCode switch
            {
                System.Net.HttpStatusCode.Unauthorized => "GitHub rechazo la autenticacion (HTTP 401). Revisa o reemplaza el token en Credenciales.",
                System.Net.HttpStatusCode.Forbidden => "GitHub denego el acceso (HTTP 403). Revisa que el token tenga acceso de lectura a este repositorio y las autorizaciones de la organizacion.",
                System.Net.HttpStatusCode.NotFound => "Repositorio no encontrado o no visible con esta credencial (HTTP 404). Revisa el enlace y el acceso del token.",
                _ => "No se pudo verificar el acceso a GitHub. Revisa la conexion e intenta nuevamente."
            };
            return new(false, mensaje, (int?)ex.StatusCode);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(false, "GitHub no respondio a tiempo. No se confirmo el acceso; intenta nuevamente.");
        }
    }
}
