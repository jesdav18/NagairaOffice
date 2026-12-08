using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Application;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Infrastructure;

public partial class TransporteExterno(ICredencialExterna credenciales) : ITransporteExterno, ITransporteBinario
{
    public async Task<RespuestaExterna> EnviarAsync(PeticionExterna peticion, CancellationToken ct)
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
            if (peticion.Conexion.Autenticacion == "BEARER")
                request.Headers.Authorization = new("Bearer", secreto);
            else request.Headers.Add(peticion.Conexion.CabeceraCredencial!, secreto);
        }
        if (peticion.Cuerpo is not null) request.Content = new StringContent(peticion.Cuerpo, Encoding.UTF8, "application/json");
        using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
        ReglasRegistro.Requerir((int)response.StatusCode < 300 || (int)response.StatusCode >= 400, "Redireccion externa rechazada.");
        await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
        var contenido = response.Content.Headers.ContentType?.MediaType == "text/event-stream"
            ? await LeerEventosAsync(stream, peticion.IdRespuesta, peticion.MaxBytes, timeout.Token)
            : await LeerAsync(stream, peticion.MaxBytes, timeout.Token);
        if (secreto is not null)
        {
            foreach (var valor in new[] { secreto, Uri.EscapeDataString(secreto), JsonSerializer.Serialize(secreto)[1..^1], Convert.ToBase64String(Encoding.UTF8.GetBytes(secreto)) })
                contenido = contenido.Replace(valor, "[REDACTADO]", StringComparison.Ordinal);
        }
        var sesion = response.Headers.TryGetValues("Mcp-Session-Id", out var valores) ? valores.Single() : null;
        ReglasRegistro.Requerir(sesion is null || sesion.All(x => x >= 0x21 && x <= 0x7e), "Sesion MCP invalida.");
        return new((int)response.StatusCode, contenido, sesion);
    }

    protected virtual HttpMessageHandler CrearHandler()
    {
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.None,
            ConnectCallback = ConectarAsync
        };
    }

    private static async ValueTask<Stream> ConectarAsync(SocketsHttpConnectionContext contexto, CancellationToken ct)
    {
        var direcciones = await Dns.GetHostAddressesAsync(contexto.DnsEndPoint.Host, ct);
        ReglasRegistro.Requerir(direcciones.Length > 0 && direcciones.All(RedExterna.Publica), "Red privada, local o reservada no autorizada.");
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp);
        try
        {
            await socket.ConnectAsync(new IPEndPoint(direcciones[0], contexto.DnsEndPoint.Port), ct);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static async Task<string> LeerAsync(Stream stream, long maximo, CancellationToken ct)
    {
        using var buffer = new MemoryStream();
        var bloque = new byte[8192];
        int leidos;
        while ((leidos = await stream.ReadAsync(bloque, ct)) > 0)
        {
            ReglasRegistro.Requerir(buffer.Length + leidos <= maximo, "Respuesta externa demasiado grande.");
            buffer.Write(bloque, 0, leidos);
        }
        return Encoding.UTF8.GetString(buffer.ToArray());
    }

    private static async Task<string> LeerEventosAsync(Stream stream, string? id, long maximo, CancellationToken ct)
    {
        var linea = new List<byte>();
        var datos = new StringBuilder();
        var uno = new byte[1];
        long total = 0;
        while (await stream.ReadAsync(uno, ct) > 0)
        {
            ReglasRegistro.Requerir(++total <= maximo, "Flujo MCP demasiado grande.");
            if (uno[0] != 10)
            {
                linea.Add(uno[0]);
                continue;
            }
            var texto = Encoding.UTF8.GetString(linea.ToArray()).TrimEnd('\r');
            linea.Clear();
            if (texto.StartsWith("data:", StringComparison.Ordinal)) datos.AppendLine(texto[5..].TrimStart(' '));
            if (texto.Length != 0 || datos.Length == 0) continue;
            var mensaje = datos.ToString();
            datos.Clear();
            using var json = JsonDocument.Parse(mensaje);
            if (json.RootElement.TryGetProperty("id", out var identificador) && identificador.ToString() == id
                && (json.RootElement.TryGetProperty("result", out _) || json.RootElement.TryGetProperty("error", out _))) return mensaje;
            ReglasRegistro.Requerir(!json.RootElement.TryGetProperty("id", out _), "Solicitudes del servidor MCP no habilitadas.");
        }
        throw new DomainValidationException("El flujo MCP termino sin respuesta.");
    }
}
