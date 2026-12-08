using System.Text;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure;

public partial class TransporteExterno
{
    public async Task<RespuestaBinaria> EnviarAsync(PeticionExterna peticion, byte[]? cuerpo,
        string tipoContenido, string? usuarioToken, CancellationToken ct)
    {
        var origen = RedExterna.Destino(peticion.Conexion.UrlBase);
        ReglasRegistro.Requerir(peticion.Destino.Scheme == "https" && peticion.Destino.UserInfo.Length == 0
            && peticion.Destino.Fragment.Length == 0
            && peticion.Destino.GetLeftPart(UriPartial.Authority) == origen.GetLeftPart(UriPartial.Authority), "Destino no autorizado.");
        var secreto = await credenciales.ResolverAsync(peticion, ct);
        using var handler = CrearHandler();
        using var client = new HttpClient(handler) { Timeout = Timeout.InfiniteTimeSpan };
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(peticion.Conexion.TimeoutSegundos));
        using var request = new HttpRequestMessage(new HttpMethod(peticion.Metodo), peticion.Destino);
        foreach (var header in peticion.Cabeceras) request.Headers.Add(header.Key, header.Value);
        if (secreto is not null)
        {
            ReglasRegistro.Requerir(!string.IsNullOrEmpty(usuarioToken) && !usuarioToken.Contains(':')
                && !usuarioToken.Any(char.IsControl), "Usuario de token invalido.");
            request.Headers.Authorization = new("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes(usuarioToken + ":" + secreto)));
        }
        if (cuerpo is not null)
        {
            ReglasRegistro.Requerir(cuerpo.Length <= peticion.MaxBytes, "Peticion Git demasiado grande.");
            request.Content = new ByteArrayContent(cuerpo);
            request.Content.Headers.ContentType = new(tipoContenido);
        }
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException("El servidor Git rechazo la solicitud.", null, response.StatusCode);
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        using var bytes = new MemoryStream();
        var buffer = new byte[8192];
        int count;
        while ((count = await stream.ReadAsync(buffer, timeout.Token)) > 0)
        {
            ReglasRegistro.Requerir(bytes.Length + count <= peticion.MaxBytes, "Respuesta Git demasiado grande.");
            bytes.Write(buffer, 0, count);
        }
        var result = bytes.ToArray();
        if (secreto is not null)
        {
            var originales = new[] { secreto, usuarioToken + ":" + secreto, Convert.ToBase64String(Encoding.UTF8.GetBytes(usuarioToken + ":" + secreto)) };
            ReglasRegistro.Requerir(originales.All(x => result.AsSpan().IndexOf(Encoding.UTF8.GetBytes(x)) < 0),
                "El servidor devolvio informacion de autenticacion.");
        }
        return new((int)response.StatusCode, result, response.Content.Headers.ContentType?.MediaType ?? "application/octet-stream");
    }
}
