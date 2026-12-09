using System.Text.Json;
using System.Net.Http.Headers;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Providers;

public sealed class AnthropicProveedor(TransporteProveedor transporte) : IProveedorIa
{
    public string Codigo => "ANTHROPIC";
    public bool AdmiteFunciones => true;

    public async Task<RespuestaProveedor> EnviarAsync(ConexionProveedor conexion, Secreto secreto, PeticionProveedor peticion, CancellationToken cancellationToken)
    {
        var cuerpo = JsonSerializer.SerializeToNode(new
        {
            model = peticion.Modelo,
            max_tokens = peticion.MaxTokensSalida,
            system = peticion.Instrucciones ?? "",
            messages = peticion.Historial.Select(m => new { role = m.Rol, content = m.Texto }).ToArray()
        })!;
        if (peticion.Funciones.Count > 0)
        {
            cuerpo["tools"] = JsonSerializer.SerializeToNode(peticion.Funciones.Select(funcion => new
            {
                name = funcion.Nombre, description = funcion.Descripcion, input_schema = funcion.Esquema
            }));
            cuerpo["tool_choice"] = JsonSerializer.SerializeToNode(new
            {
                type = "auto", disable_parallel_tool_use = true
            });
        }

        using var documento = await transporte.EnviarAsync(conexion, transporte.Configuracion(Codigo).RutaGeneracion,
            HttpMethod.Post, cuerpo, mensaje => Autenticar(mensaje, secreto), cancellationToken);
        var raiz = documento.RootElement;
        var uso = raiz.Campo("usage");
        var cacheLectura = uso.Numero("cache_read_input_tokens");
        var cacheEscritura = uso.Numero("cache_creation_input_tokens");
        var texto = string.Concat(raiz.Lista("content").Where(item => item.Texto("type") == "text").Select(item => item.Texto("text")));
        var funciones = raiz.Lista("content").Where(item => item.Texto("type") == "tool_use")
            .Select(item => new LlamadaFuncionModelo(item.Texto("name") ?? "",
                item.Campo("input").ValueKind == JsonValueKind.Object ? item.Campo("input").GetRawText() : "",
                item.Texto("id"))).ToArray();
        var motivo = raiz.Texto("stop_reason");
        var completa = motivo is "end_turn" or "stop_sequence" && !string.IsNullOrWhiteSpace(texto)
            || motivo == "tool_use" && funciones.Length > 0;
        return new RespuestaProveedor(texto, JsonProveedor.Sumar(uso.Numero("input_tokens"), cacheLectura, cacheEscritura),
            uso.Numero("output_tokens"), cacheLectura is null or 0 && cacheEscritura is null or 0,
            completa)
        {
            FuncionesInvocadas = funciones,
            Finalizada = motivo is not null,
            FalloRecuperable = motivo == "max_tokens" || motivo is "end_turn" or "stop_sequence" && !completa,
            LimiteSalidaAlcanzado = motivo == "max_tokens",
            MotivoFinalizacion = $"Motivo del proveedor: {motivo ?? "no informado"}.",
            MetadatosRespuesta = JsonSerializer.Serialize(new
            {
                motivo, maxTokensSalidaSolicitados = peticion.MaxTokensSalida
            }),
            TokensCacheLectura = cacheLectura,
            TokensCacheEscritura = cacheEscritura,
            UsoOriginal = uso.ValueKind == JsonValueKind.Object ? uso.GetRawText() : null,
            Identificador = raiz.Texto("id")
        };
    }

    public Task<IReadOnlyList<ModeloDescubierto>> DescubrirAsync(ConexionProveedor conexion, Secreto secreto, CancellationToken cancellationToken)
    {
        return CatalogoPaginado.DescargarAsync(transporte, conexion, "after_id",
            mensaje => Autenticar(mensaje, secreto), InterpretarPagina, cancellationToken);
    }

    private static PaginaModelos InterpretarPagina(JsonElement raiz)
    {
        raiz.RequerirLista("data");
        var siguiente = raiz.Campo("has_more").ValueKind == JsonValueKind.False ? null : raiz.RequerirTexto("last_id");
        return new PaginaModelos(raiz.Lista("data").Select(MapearModelo).ToArray(), siguiente);
    }

    private static ModeloDescubierto MapearModelo(JsonElement item)
    {
        var detalles = item.Campo("capabilities");
        IReadOnlySet<string>? capacidades = detalles.ValueKind == JsonValueKind.Object
            ? detalles.EnumerateObject().Where(propiedad => propiedad.Value.Campo("supported").ValueKind == JsonValueKind.True)
                .Select(propiedad => "ANTHROPIC_" + propiedad.Name.ToUpperInvariant()).ToHashSet(StringComparer.Ordinal)
            : null;
        return new ModeloDescubierto(item.RequerirTexto("id"), item.Texto("display_name") ?? item.RequerirTexto("id"),
            null, item.Numero("max_input_tokens"), item.Entero("max_tokens"), capacidades);
    }

    private void Autenticar(HttpRequestMessage mensaje, Secreto secreto)
    {
        mensaje.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secreto.Leer());
        mensaje.Headers.Add("anthropic-version", transporte.Configuracion(Codigo).VersionApi);
    }
}
