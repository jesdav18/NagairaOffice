using System.Security.Claims;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.CatalogoGrafico.Application;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.OficinasUsuarios.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.CatalogoGrafico.Infrastructure;

public sealed class AccesoCatalogo(IHttpContextAccessor context, IIntegridadRepository integridad, IOptions<CatalogoOptions> options) : IAccesoCatalogo
{
    public async Task ExigirAsync(Guid? oficina, bool escritura, CancellationToken ct)
    {
        var user = context.HttpContext?.User;
        if (user?.Identity?.IsAuthenticated != true) throw new AccesoDenegadoException("Inicie sesion.");
        if (escritura)
        {
            var request = context.HttpContext!.Request;
            if (request.Headers["X-Nagaira-Request"] != "1" || (request.Headers.Origin.Count > 0 && request.Headers.Origin != $"{request.Scheme}://{request.Host}"))
                throw new AccesoDenegadoException("Origen de solicitud no permitido.");
        }
        if (!oficina.HasValue)
        {
            if (escritura && !user.IsInRole("ADMIN")) throw new AccesoDenegadoException("Solo administradores pueden modificar recursos globales.");
            return;
        }
        if (!await integridad.ExisteAsync<Oficina>(x => x.Id == oficina.Value, ct)) throw new AccesoDenegadoException("Oficina no disponible.");
        if (user.IsInRole("ADMIN")) return;
        if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var usuario)) throw new AccesoDenegadoException("Sesion invalida.");
        var miembro = await integridad.ObtenerAsync<OficinaUsuario>(x => x.OficinaId == oficina.Value && x.UsuarioId == usuario && x.Activo, ct);
        if (miembro is null || (escritura && !options.Value.RolesEdicion.Contains(miembro.Rol))) throw new AccesoDenegadoException("No tiene permiso sobre esta oficina.");
    }
}
public sealed class AlmacenGrafico : IAlmacenGrafico
{
    private readonly string directorio;
    public AlmacenGrafico(IOptions<CatalogoOptions> options, IWebHostEnvironment environment)
    {
        directorio = Path.GetFullPath(options.Value.Directorio, environment.ContentRootPath);
        var publico = Path.GetFullPath(environment.WebRootPath).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        if ((directorio + Path.DirectorySeparatorChar).StartsWith(publico, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("El almacen grafico no puede estar en wwwroot.");
    }
    private string Ruta(string clave)
    {
        if (!Guid.TryParseExact(clave, "N", out var id)) throw new InvalidOperationException("Clave de archivo invalida.");
        return Path.Combine(directorio, id.ToString("N") + ".asset");
    }
    public async Task GuardarAsync(string clave, byte[] bytes, CancellationToken ct)
    {
        Directory.CreateDirectory(directorio);
        var final = Ruta(clave);
        var temporal = final + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try { await File.WriteAllBytesAsync(temporal, bytes, ct); File.Move(temporal, final, false); }
        finally { if (File.Exists(temporal)) File.Delete(temporal); }
    }
    public Task<Stream> AbrirAsync(string clave, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var ruta = Ruta(clave);
        if (!File.Exists(ruta)) throw new ResourceNotFoundException("El archivo no esta disponible en el almacen.");
        return Task.FromResult<Stream>(new FileStream(ruta, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous));
    }
}
