using System.Net.Http.Headers;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Providers;

public sealed class OpenAiProveedor(TransporteProveedor transporte) : IProveedorIa
{
    public string Codigo => "OPENAI";

    public async Task<RespuestaProveedor> EnviarAsync(ConexionProveedor conexion, Secreto secreto, PeticionProveedor peticion, CancellationToken cancellationToken)
    {
        var configuracion = transporte.Configuracion(Codigo);
        var cuerpo = new { model = peticion.Modelo, input = peticion.Historial.Select(m => new { role = m.Rol, content = m.Texto }).ToArray(), instructions = peticion.Instrucciones, max_output_tokens = peticion.MaxTokensSalida, store = false };
        using var documento = await transporte.EnviarAsync(conexion, configuracion.RutaGeneracion, HttpMethod.Post, cuerpo,
            mensaje => mensaje.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secreto.Leer()), cancellationToken);
        var raiz = documento.RootElement;
        var texto = string.Concat(raiz.Lista("output").Where(item => item.Texto("type") == "message")
            .SelectMany(item => item.Lista("content")).Where(item => item.Texto("type") == "output_text")
            .Select(item => item.Texto("text")));
        var uso = raiz.Campo("usage");
        var detalles = uso.Campo("input_tokens_details");
        return new RespuestaProveedor(texto, uso.Numero("input_tokens"), uso.Numero("output_tokens"),
            detalles.Numero("cached_tokens") is null or 0 && detalles.Numero("cache_write_tokens") is null or 0,
            raiz.Texto("status") == "completed" && !string.IsNullOrEmpty(texto));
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
