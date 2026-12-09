using System.Text.Json.Nodes;
using Nagaira.Office.Features.AgentRuntime.Domain;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public interface IContextoOperativo
{
    string Preparar(string contexto, string protocolo, long limite);
}

public sealed class ContextoOperativo(IContadorTokens contador) : IContextoOperativo
{
    public string Preparar(string contexto, string protocolo, long limite)
    {
        var raiz = JsonNode.Parse(contexto)!.AsObject();
        var repeticiones = new Dictionary<string, Guid>(StringComparer.Ordinal);
        var referencias = new List<object>();
        if (raiz["mensajes"] is JsonArray mensajes)
        {
            foreach (var mensaje in mensajes.OfType<JsonObject>())
            {
                var contenido = mensaje["contenido"]?.ToJsonString();
                if (contenido is null || mensaje["id"] is not JsonValue id)
                {
                    continue;
                }

                if (repeticiones.TryGetValue(contenido, out var original))
                {
                    mensaje["contenido"] = new JsonObject
                    {
                        ["contenidoIdenticoAlMensaje"] = original.ToString()
                    };
                    referencias.Add(new { mensajeId = id.GetValue<Guid>(), original });
                }
                else
                {
                    repeticiones[contenido] = id.GetValue<Guid>();
                }
            }
        }

        raiz["mensajesOmitidos"] = 0;
        raiz["contenidosReutilizados"] = System.Text.Json.JsonSerializer.SerializeToNode(referencias);
        var texto = raiz.ToJsonString();
        var medicion = contador.Medir(new(Guid.Empty, Guid.Empty, texto, 0, [], [], protocolo)
        {
            Funciones = EsquemaDecisionModelo.Funciones()
        });
        ReglasRegistro.Requerir(medicion.Entrada <= limite,
            $"El contexto esencial requiere {medicion.Entrada} tokens estimados ({medicion.Codificacion}) "
            + $"y supera el limite de {limite}. Se conserva el historial completo para su recuperacion.");
        return texto;
    }
}
