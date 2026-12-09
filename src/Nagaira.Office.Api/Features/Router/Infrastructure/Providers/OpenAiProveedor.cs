using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Providers;

public sealed class OpenAiProveedor(TransporteProveedor transporte) : IProveedorIa
{
    public string Codigo => "OPENAI";
    public bool AdmiteFunciones => true;
    public bool AdmiteObjetoJson => true;

    public async Task<RespuestaProveedor> EnviarAsync(ConexionProveedor conexion, Secreto secreto, PeticionProveedor peticion, CancellationToken cancellationToken)
    {
        var configuracion = transporte.Configuracion(Codigo);
        var cuerpo = JsonSerializer.SerializeToNode(new { model = peticion.Modelo,
            input = peticion.Historial.Select(m => new { role = m.Rol, content = m.Texto }).ToArray(),
            instructions = peticion.Instrucciones, max_output_tokens = peticion.MaxTokensSalida, store = false })!;
        if (peticion.Funciones.Count > 0)
        {
            cuerpo["tools"] = JsonSerializer.SerializeToNode(peticion.Funciones.Select(funcion => new
            {
                type = "function", name = funcion.Nombre, description = funcion.Descripcion,
                parameters = funcion.Esquema, strict = false
            }));
            cuerpo["parallel_tool_calls"] = false;
            cuerpo["tool_choice"] = "auto";
        }
        else if (peticion.ObjetoJson)
            cuerpo["text"] = JsonSerializer.SerializeToNode(new { format = new { type = "json_object" } });
        using var documento = await transporte.EnviarAsync(conexion, configuracion.RutaGeneracion, HttpMethod.Post, cuerpo,
            mensaje => mensaje.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secreto.Leer()), cancellationToken);
        var raiz = documento.RootElement;
        var mensajes = raiz.Lista("output").Where(item => item.Texto("type") == "message").ToArray();
        // Los comentarios intermedios no forman parte de la decision final.
        var finales = mensajes.Where(item => item.Texto("phase") is null or "final_answer").ToArray();
        var texto = string.Concat(finales.SelectMany(item => item.Lista("content"))
            .Where(item => item.Texto("type") == "output_text").Select(item => item.Texto("text")));
        var funciones = raiz.Lista("output").Where(item => item.Texto("type") == "function_call")
            .Select(item => new LlamadaFuncionModelo(item.Texto("name") ?? "",
                item.Texto("arguments") ?? "", item.Texto("call_id"))).ToArray();
        var uso = raiz.Campo("usage");
        var detalles = uso.Campo("input_tokens_details");
        var estado = raiz.Texto("status");
        var motivo = raiz.Campo("incomplete_details").Texto("reason");
        var codigoError = raiz.Campo("error").Texto("code");
        var rechazo = mensajes.SelectMany(item => item.Lista("content"))
            .Any(item => item.Texto("type") == "refusal");
        var completa = estado == "completed" && !rechazo
            && finales.All(item => item.Texto("status") is null or "completed")
            && raiz.Lista("output").Where(item => item.Texto("type") == "function_call")
                .All(item => item.Texto("status") is null or "completed")
            && (!string.IsNullOrWhiteSpace(texto) || funciones.Length > 0);
        return new RespuestaProveedor(texto, uso.Numero("input_tokens"), uso.Numero("output_tokens"),
            detalles.Numero("cached_tokens") is null or 0 && detalles.Numero("cache_write_tokens") is null or 0,
            completa)
        {
            FuncionesInvocadas = funciones,
            Finalizada = estado is "completed" or "incomplete" or "failed" or "cancelled",
            FalloRecuperable = !rechazo && (estado == "incomplete" && motivo == "max_output_tokens"
                || estado == "completed" && !completa),
            LimiteSalidaAlcanzado = estado == "incomplete" && motivo == "max_output_tokens",
            MotivoFinalizacion = $"Estado del proveedor: {estado ?? "ausente"}. Motivo: {motivo ?? codigoError ?? (rechazo ? "refusal" : "no informado")}.",
            TokensCacheLectura = detalles.Numero("cached_tokens"),
            TokensCacheEscritura = detalles.Numero("cache_write_tokens"),
            UsoOriginal = uso.ValueKind == JsonValueKind.Object ? uso.GetRawText() : null,
            Identificador = raiz.Texto("id"),
            MetadatosRespuesta = JsonSerializer.Serialize(new
            {
                estado, motivo, codigoError, rechazo,
                maxTokensSalidaSolicitados = peticion.MaxTokensSalida,
                formatoSolicitado = peticion.Funciones.Count > 0 ? "function_call"
                    : peticion.ObjetoJson ? "json_object" : "text",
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
