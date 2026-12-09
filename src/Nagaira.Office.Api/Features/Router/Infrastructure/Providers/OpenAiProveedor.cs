using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Providers;

public sealed class OpenAiProveedor(TransporteProveedor transporte) : IProveedorIa
{
    public string Codigo => "OPENAI";

    public async Task<RespuestaProveedor> EnviarAsync(ConexionProveedor conexion, Secreto secreto, PeticionProveedor peticion, CancellationToken cancellationToken)
    {
        var configuracion = transporte.Configuracion(Codigo);
        var cuerpo = JsonSerializer.SerializeToNode(new { model = peticion.Modelo,
            input = peticion.Historial.Select(m => new { role = m.Rol, content = m.Texto }).ToArray(),
            instructions = peticion.Instrucciones, max_output_tokens = peticion.MaxTokensSalida, store = false })!;
        if (peticion.ObjetoJson)
            cuerpo["text"] = JsonSerializer.SerializeToNode(new { format = new { type = "json_object" } });
        using var documento = await transporte.EnviarAsync(conexion, configuracion.RutaGeneracion, HttpMethod.Post, cuerpo,
            mensaje => mensaje.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secreto.Leer()), cancellationToken);
        var raiz = documento.RootElement;
        var mensajes = raiz.Lista("output").Where(item => item.Texto("type") == "message").ToArray();
        // Los comentarios intermedios no forman parte de la decision final.
        var finales = mensajes.Where(item => item.Texto("phase") is null or "final_answer").ToArray();
        var texto = string.Concat(finales.SelectMany(item => item.Lista("content"))
            .Where(item => item.Texto("type") == "output_text").Select(item => item.Texto("text")));
        var uso = raiz.Campo("usage");
        var detalles = uso.Campo("input_tokens_details");
        return new RespuestaProveedor(texto, uso.Numero("input_tokens"), uso.Numero("output_tokens"),
            detalles.Numero("cached_tokens") is null or 0 && detalles.Numero("cache_write_tokens") is null or 0,
            raiz.Texto("status") == "completed" && finales.All(item => item.Texto("status") is null or "completed") && !string.IsNullOrEmpty(texto))
        {
            TokensCacheLectura = detalles.Numero("cached_tokens"),
            TokensCacheEscritura = detalles.Numero("cache_write_tokens"),
            UsoOriginal = uso.ValueKind == JsonValueKind.Object ? uso.GetRawText() : null,
            Identificador = raiz.Texto("id"),
            MetadatosRespuesta = JsonSerializer.Serialize(new { formatoSolicitado = peticion.ObjetoJson ? "json_object" : "text",
                mensajes = mensajes.Select(item => new { id = item.Texto("id"), fase = item.Texto("phase"),
                    estado = item.Texto("status"), seleccionado = item.Texto("phase") is null or "final_answer",
                    bloques = item.Lista("content").Select(b => new { tipo = b.Texto("type"), caracteres = b.Texto("text")?.Length }) }) })
        };
    }

    public async Task<IReadOnlyList<ModeloDescubierto>> DescubrirAsync(ConexionProveedor conexion, Secreto secreto, CancellationToken cancellationToken)
    {
        using var documento = await transporte.EnviarAsync(conexion, transporte.Configuracion(Codigo).RutaModelos,
            HttpMethod.Get, null, mensaje => mensaje.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secreto.Leer()), cancellationToken);
        documento.RootElement.RequerirLista("data");
        return documento.RootElement.Lista("data").Select(item => new ModeloDescubierto(
            item.RequerirTexto("id"), item.RequerirTexto("id"), null, null, null, null)).ToArray();
    }
}
