using System.Text.Json;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Application;

public sealed class ClienteMcp(ITransporteExterno transporte)
{
    public const string Version = "2025-11-25";

    public async Task<SesionMcp> AbrirAsync(Guid oficina, Guid? credencial, ConfiguracionExterna configuracion,
        long? versionCredencial, CancellationToken ct)
    {
        var sesion = new SesionMcp(transporte, oficina, credencial, configuracion, versionCredencial);
        var resultado = await sesion.LlamarAsync("initialize", new
        {
            protocolVersion = Version,
            capabilities = new { },
            clientInfo = new { name = "NagairaOffice", version = "1.0" }
        }, ct);
        ReglasRegistro.Requerir(resultado.GetProperty("protocolVersion").GetString() == Version,
            "Version MCP no compatible.");
        ReglasRegistro.Requerir(resultado.GetProperty("capabilities").TryGetProperty("tools", out _), "El servidor MCP no ofrece herramientas.");
        await sesion.NotificarAsync("notifications/initialized", ct);
        return sesion;
    }
}

public sealed class SesionMcp(ITransporteExterno transporte, Guid oficina, Guid? credencial,
    ConfiguracionExterna configuracion, long? versionCredencial)
{
    private string? sesion;
    private bool inicializada;

    public async Task<JsonElement> LlamarAsync(string metodo, object parametros, CancellationToken ct)
    {
        var id = Guid.NewGuid().ToString("N");
        var respuesta = await EnviarAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", id, method = metodo, @params = parametros }), id, ct);
        ReglasRegistro.Requerir(respuesta.Estado is >= 200 and < 300, "El servidor MCP rechazo la solicitud.");
        using var json = JsonDocument.Parse(respuesta.Contenido);
        var raiz = json.RootElement;
        ReglasRegistro.Requerir(raiz.GetProperty("jsonrpc").GetString() == "2.0" && raiz.GetProperty("id").ToString() == id,
            "Respuesta MCP no correlacionada.");
        ReglasRegistro.Requerir(!raiz.TryGetProperty("error", out _), "El servidor MCP informo un error.");
        if (!inicializada) sesion = respuesta.Sesion;
        inicializada = true;
        return raiz.GetProperty("result").Clone();
    }

    public async Task NotificarAsync(string metodo, CancellationToken ct)
    {
        var respuesta = await EnviarAsync(JsonSerializer.Serialize(new { jsonrpc = "2.0", method = metodo }), null, ct);
        ReglasRegistro.Requerir(respuesta.Estado is >= 200 and < 300, "Notificacion MCP rechazada.");
    }

    private Task<RespuestaExterna> EnviarAsync(string cuerpo, string? id, CancellationToken ct)
    {
        var cabeceras = new Dictionary<string, string> { ["Accept"] = "application/json, text/event-stream" };
        if (inicializada) cabeceras["MCP-Protocol-Version"] = ClienteMcp.Version;
        if (sesion is not null) cabeceras["Mcp-Session-Id"] = sesion;
        return transporte.EnviarAsync(new(oficina, credencial, configuracion, RedExterna.Destino(configuracion.UrlBase),
            "POST", cuerpo, cabeceras, configuracion.MaxRespuestaBytes, id, versionCredencial), ct);
    }
}
