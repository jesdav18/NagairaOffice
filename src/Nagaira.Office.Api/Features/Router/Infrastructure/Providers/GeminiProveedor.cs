using System.Text.Json;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Providers;

public sealed class GeminiProveedor(TransporteProveedor transporte) : IProveedorIa
{
    public string Codigo => "GEMINI";
    public bool AdmiteFunciones => true;
    public bool AdmiteObjetoJson => true;

    public async Task<RespuestaProveedor> EnviarAsync(ConexionProveedor conexion, Secreto secreto, PeticionProveedor peticion, CancellationToken cancellationToken)
    {
        var identificador = peticion.Modelo.StartsWith("models/", StringComparison.Ordinal) ? peticion.Modelo[7..] : peticion.Modelo;
        var ruta = transporte.Configuracion(Codigo).RutaGeneracion.Replace("{modelo}", Uri.EscapeDataString(identificador), StringComparison.Ordinal);
        var cuerpo = JsonSerializer.SerializeToNode(new
        {
            systemInstruction = new { parts = new[] { new { text = peticion.Instrucciones ?? "" } } },
            contents = peticion.Historial.Select(m => new { role = m.Rol == "assistant" ? "model" : "user", parts = new[] { new { text = m.Texto } } }).ToArray(),
            generationConfig = new { maxOutputTokens = peticion.MaxTokensSalida }
        })!;
        if (peticion.Funciones.Count > 0)
        {
            cuerpo["tools"] = JsonSerializer.SerializeToNode(new[] { new
            {
                functionDeclarations = peticion.Funciones.Select(funcion => new
                {
                    name = funcion.Nombre, description = funcion.Descripcion,
                    parametersJsonSchema = funcion.Esquema
                }).ToArray()
            } });
        }
        else if (peticion.ObjetoJson)
        {
            cuerpo["generationConfig"]!["responseMimeType"] = "application/json";
        }

        using var documento = await transporte.EnviarAsync(conexion, ruta, HttpMethod.Post, cuerpo,
            mensaje => mensaje.Headers.Add("x-goog-api-key", secreto.Leer()), cancellationToken);
        var raiz = documento.RootElement;
        var candidatos = raiz.Lista("candidates").ToArray();
        var texto = candidatos.Length == 1
            ? string.Concat(candidatos[0].Campo("content").Lista("parts")
                .Where(item => item.Campo("thought").ValueKind != JsonValueKind.True).Select(item => item.Texto("text")))
            : string.Empty;
        var funciones = candidatos.SelectMany(item => item.Campo("content").Lista("parts"))
            .Where(item => item.Campo("functionCall").ValueKind == JsonValueKind.Object)
            .Select(item => item.Campo("functionCall"))
            .Select(item => new LlamadaFuncionModelo(item.Texto("name") ?? "",
                item.Campo("args").ValueKind == JsonValueKind.Object ? item.Campo("args").GetRawText() : "",
                item.Texto("id"))).ToArray();
        var uso = raiz.Campo("usageMetadata");
        var motivo = candidatos.Length == 1 ? candidatos[0].Texto("finishReason") : null;
        var bloqueo = raiz.Campo("promptFeedback").Texto("blockReason");
        var completa = candidatos.Length == 1 && motivo == "STOP" && bloqueo is null
            && (!string.IsNullOrWhiteSpace(texto) || funciones.Length > 0);
        return new RespuestaProveedor(texto, uso.Numero("promptTokenCount"),
            JsonProveedor.Sumar(uso.Numero("candidatesTokenCount"), uso.Numero("thoughtsTokenCount")),
            uso.Numero("cachedContentTokenCount") is null or 0,
            completa)
        {
            FuncionesInvocadas = funciones,
            Finalizada = bloqueo is not null || candidatos.Length > 0
                && candidatos.All(item => item.Texto("finishReason") is not null and not "FINISH_REASON_UNSPECIFIED"),
            FalloRecuperable = bloqueo is null && candidatos.Length == 1
                && (motivo == "MAX_TOKENS" || motivo == "STOP" && !completa),
            LimiteSalidaAlcanzado = motivo == "MAX_TOKENS",
            MotivoFinalizacion = $"Motivo del proveedor: {motivo ?? bloqueo ?? "no informado"}.",
            MetadatosRespuesta = JsonSerializer.Serialize(new
            {
                motivos = candidatos.Select(item => item.Texto("finishReason")), bloqueo,
                maxTokensSalidaSolicitados = peticion.MaxTokensSalida
            }),
            TokensCacheLectura = uso.Numero("cachedContentTokenCount"),
            UsoOriginal = uso.ValueKind == JsonValueKind.Object ? uso.GetRawText() : null,
            Identificador = raiz.Texto("responseId")
        };
    }

    public Task<IReadOnlyList<ModeloDescubierto>> DescubrirAsync(ConexionProveedor conexion, Secreto secreto, CancellationToken cancellationToken)
    {
        return CatalogoPaginado.DescargarAsync(transporte, conexion, "pageToken",
            mensaje => mensaje.Headers.Add("x-goog-api-key", secreto.Leer()), InterpretarPagina, cancellationToken);
    }

    private static PaginaModelos InterpretarPagina(JsonElement raiz)
    {
        raiz.RequerirLista("models");
        return new PaginaModelos(raiz.Lista("models").Select(MapearModelo).ToArray(), raiz.Texto("nextPageToken"));
    }

    private static ModeloDescubierto MapearModelo(JsonElement item)
    {
        IReadOnlySet<string>? capacidades = null;
        if (item.Campo("supportedGenerationMethods").ValueKind == JsonValueKind.Array)
        {
            capacidades = item.Lista("supportedGenerationMethods").Any(valor => valor.GetString() == "generateContent")
                ? new HashSet<string> { "TEXTO" } : new HashSet<string>();
        }
        return new ModeloDescubierto(item.RequerirTexto("name"), item.Texto("displayName") ?? item.RequerirTexto("name"),
            item.Texto("description"), item.Numero("inputTokenLimit"), item.Entero("outputTokenLimit"), capacidades);
    }
}
