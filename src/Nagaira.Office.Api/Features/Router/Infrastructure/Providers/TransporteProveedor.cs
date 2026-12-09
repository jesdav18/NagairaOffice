using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Router.Application;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Providers;

public sealed class TransporteProveedor(IHttpClientFactory clientes, IOptions<RouterOptions> options)
{
    public ProveedorOptions Configuracion(string codigo)
    {
        return options.Value.Proveedores.GetValueOrDefault(codigo)
            ?? throw new FalloProveedor("PROVEEDOR_NO_CONFIGURADO") { RechazoConfirmado = true };
    }

    public async Task<JsonDocument> EnviarAsync(
        ConexionProveedor conexion,
        string ruta,
        HttpMethod metodo,
        object? cuerpo,
        Action<HttpRequestMessage> autenticar,
        CancellationToken cancellationToken)
    {
        var destino = ValidarDestino(conexion, ruta);
        using var peticion = new HttpRequestMessage(metodo, destino);
        if (cuerpo is not null)
        {
            peticion.Content = JsonContent.Create(cuerpo);
        }
        try
        {
            autenticar(peticion);
            using var cliente = clientes.CreateClient("RouterIa");
            using var respuesta = await cliente.SendAsync(peticion, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!respuesta.IsSuccessStatusCode)
            {
                string? detalle = null;
                try
                {
                    using var error = JsonDocument.Parse(await LeerLimitadoAsync(respuesta, cancellationToken));
                    if (error.RootElement.TryGetProperty("error", out var info) && info.ValueKind == JsonValueKind.Object)
                    {
                        var diagnostico = new Dictionary<string, string>();
                        foreach (var campo in new[] { "code", "type", "param", "message" })
                            if (info.TryGetProperty(campo, out var valor) && valor.ValueKind == JsonValueKind.String)
                            {
                                var texto = valor.GetString()!;
                                foreach (var secreto in peticion.Headers.SelectMany(x => x.Value)
                                    .Append(peticion.Headers.Authorization?.Parameter).Where(x => !string.IsNullOrEmpty(x)))
                                {
                                    texto = texto.Replace(secreto!, "[REDACTADO]", StringComparison.Ordinal)
                                        .Replace(Uri.EscapeDataString(secreto!), "[REDACTADO]", StringComparison.Ordinal);
                                }
                                diagnostico[campo] = texto.Length > 2000 ? texto[..2000] : texto;
                            }
                        detalle = JsonSerializer.Serialize(diagnostico);
                    }
                }
                catch (Exception ex) when (ex is JsonException or FalloProveedor or IOException or OperationCanceledException) { }
                var estado = respuesta.StatusCode;
                var codigo = estado == HttpStatusCode.TooManyRequests ? "LIMITE_PROVEEDOR"
                    : estado is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ? "CREDENCIAL_RECHAZADA"
                    : $"HTTP_{(int)estado}";
                throw new FalloProveedor(codigo, estado is HttpStatusCode.TooManyRequests
                    or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden or HttpStatusCode.NotFound)
                {
                    RechazoConfirmado = (int)estado is 400 or 401 or 403 or 404 or 422 or 429,
                    Detalle = detalle,
                    RequiereCredencialAlternativa = estado is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden,
                    RequiereModeloAlternativo = estado == HttpStatusCode.NotFound,
                    IdentificadorProveedor = respuesta.Headers.TryGetValues("x-request-id", out var ids) ? ids.FirstOrDefault() : null
                };
            }
            var contenido = await LeerLimitadoAsync(respuesta, cancellationToken);
            return JsonDocument.Parse(contenido);
        }
        catch (HttpRequestException)
        {
            throw new FalloProveedor("TRANSPORTE_INDETERMINADO");
        }
        catch (IOException)
        {
            throw new FalloProveedor("RESPUESTA_INTERRUMPIDA");
        }
        catch (JsonException)
        {
            throw new FalloProveedor("RESPUESTA_INVALIDA");
        }
        catch (FormatException)
        {
            throw new FalloProveedor("CONFIGURACION_INVALIDA");
        }
    }

    public int MaxPaginas => options.Value.MaxPaginasCatalogo;

    private Uri ValidarDestino(ConexionProveedor conexion, string ruta)
    {
        var configuracion = Configuracion(conexion.Codigo);
        if (!Uri.TryCreate(configuracion.UrlBase, UriKind.Absolute, out var permitida)
            || permitida.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(permitida.UserInfo)
            || !string.Equals(configuracion.UrlBase.TrimEnd('/'), conexion.UrlBase.TrimEnd('/'), StringComparison.OrdinalIgnoreCase)
            || !Uri.TryCreate(permitida, ruta, out var destino)
            || destino.Scheme != permitida.Scheme || destino.Authority != permitida.Authority
            || !string.IsNullOrEmpty(destino.UserInfo))
        {
            throw new FalloProveedor("DESTINO_NO_AUTORIZADO") { RechazoConfirmado = true };
        }
        return destino;
    }

    private async Task<byte[]> LeerLimitadoAsync(HttpResponseMessage respuesta, CancellationToken cancellationToken)
    {
        var limite = options.Value.MaxRespuestaBytes;
        if (respuesta.Content.Headers.ContentLength > limite)
        {
            throw new FalloProveedor("RESPUESTA_DEMASIADO_GRANDE");
        }
        await using var entrada = await respuesta.Content.ReadAsStreamAsync(cancellationToken);
        using var salida = new MemoryStream();
        var buffer = new byte[Math.Min(limite, 8192)];
        int leidos;
        while ((leidos = await entrada.ReadAsync(buffer, cancellationToken)) != 0)
        {
            if (salida.Length + leidos > limite)
            {
                throw new FalloProveedor("RESPUESTA_DEMASIADO_GRANDE");
            }
            salida.Write(buffer, 0, leidos);
        }
        return salida.ToArray();
    }
}
