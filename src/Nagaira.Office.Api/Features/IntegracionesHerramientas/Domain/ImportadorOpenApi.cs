using System.Text.Json;
using System.Text;
using System.Text.Json.Nodes;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Domain;

public sealed record ContratoImportado(string Codigo, string Nombre, string Descripcion,
    string EsquemaEntrada, string EsquemaSalida, string ConfiguracionOperacion);

public static class ImportadorOpenApi
{
    public static IReadOnlyList<ContratoImportado> Importar(string documento, long? maximoBytes = null)
    {
        var raiz = JsonNode.Parse(JsonOperacion.Canonico(documento))!;
        var version = raiz["openapi"]?.GetValue<string>() ?? "";
        ReglasRegistro.Requerir(version.StartsWith("3.0.") || version.StartsWith("3.1."), "Importa OpenAPI 3.0 o 3.1 en JSON.");
        var presupuesto = maximoBytes ?? Encoding.UTF8.GetByteCount(documento);
        raiz = Resolver(raiz, raiz, new HashSet<string>(), ref presupuesto);
        var resultado = new List<ContratoImportado>();
        foreach (var (ruta, path) in raiz["paths"]!.AsObject())
        {
            var elemento = path!.AsObject();
            foreach (var (metodo, operacion) in elemento)
            {
                if (metodo is not ("get" or "post" or "put" or "patch" or "delete")) continue;
                resultado.Add(Convertir(raiz, ruta, metodo, elemento, operacion!));
            }
        }
        ReglasRegistro.Requerir(resultado.Select(x => x.Codigo).Distinct().Count() == resultado.Count, "operationId repetido.");
        return resultado;
    }

    private static ContratoImportado Convertir(JsonNode raiz, string ruta, string metodo, JsonObject path, JsonNode operacion)
    {
        var op = operacion;
        var propiedades = new JsonObject();
        var requeridos = new JsonArray();
        var argumentos = new Dictionary<string, VinculoExterno>();
        var query = new List<string>();
        var body = new List<string>();
        var parametros = (path["parameters"]?.AsArray() ?? []).Concat(op["parameters"]?.AsArray() ?? []);
        foreach (var parametro in parametros)
        {
            var p = parametro!;
            var nombre = p["name"]!.GetValue<string>();
            var ubicacion = p["in"]!.GetValue<string>();
            ReglasRegistro.Requerir(ubicacion is "path" or "query", "Solo se importan parametros path y query; configura autenticacion en la conexion.");
            ReglasRegistro.Requerir(!argumentos.ContainsKey(nombre), "Parametro repetido; revisa la operacion.");
            var schema = p["schema"] ?? throw new DomainValidationException("Parametro sin esquema.");
            if (ubicacion == "path") argumentos[nombre] = new("RECURSO", nombre, null, null);
            else
            {
                ReglasRegistro.Requerir(schema["type"]?.GetValue<string>() is "string" or "integer" or "number" or "boolean",
                    "Query requiere parametros escalares.");
                propiedades[nombre] = schema.DeepClone();
                argumentos[nombre] = new("PARAMETRO", nombre, null, null);
                query.Add(nombre);
                if (p["required"]?.GetValue<bool>() == true) requeridos.Add(nombre);
            }
        }
        if (op["requestBody"] is not null)
        {
            var request = op["requestBody"]!;
            var schema = request["content"]?["application/json"]?["schema"];
            ReglasRegistro.Requerir(schema?["type"]?.GetValue<string>() == "object", "Solo se importan cuerpos JSON objeto.");
            foreach (var (nombre, prop) in schema!["properties"]!.AsObject())
            {
                ReglasRegistro.Requerir(!argumentos.ContainsKey(nombre), "Nombre de cuerpo y parametro en conflicto.");
                propiedades[nombre] = prop!.DeepClone();
                argumentos[nombre] = new("PARAMETRO", nombre, null, null);
                body.Add(nombre);
            }
            foreach (var requerido in schema["required"]?.AsArray() ?? []) requeridos.Add(requerido!.GetValue<string>());
        }
        var entrada = new JsonObject { ["type"] = "object", ["properties"] = propiedades,
            ["required"] = requeridos, ["additionalProperties"] = false }.ToJsonString();
        EsquemaHerramienta.ValidarDefinicion(entrada);
        var codigo = op["operationId"]?.GetValue<string>() ?? metodo + ":" + ruta;
        var config = new OperacionExterna(metodo.ToUpperInvariant(), ruta, null, argumentos,
            query.ToArray(), body.ToArray(), null, null, 0, "");
        return new(codigo, op["summary"]?.GetValue<string>() ?? codigo,
            op["description"]?.GetValue<string>() ?? codigo, entrada, "{\"type\":\"object\"}",
            JsonSerializer.Serialize(config, ConfiguracionExterna.Json));
    }

    private static JsonNode Resolver(JsonNode node, JsonNode raiz, HashSet<string> visitados, ref long presupuesto, int profundidad = 0)
    {
        ReglasRegistro.Requerir(profundidad <= 64, "Referencias OpenAPI demasiado profundas.");
        if (node is JsonObject obj && obj["$ref"] is JsonValue referencia)
        {
            var ruta = referencia.GetValue<string>();
            ReglasRegistro.Requerir(ruta.StartsWith("#/"), "No se descargan referencias OpenAPI externas.");
            ReglasRegistro.Requerir(visitados.Add(ruta), "Referencia OpenAPI circular no soportada.");
            JsonNode destino = raiz;
            foreach (var parte in ruta[2..].Split('/')) destino = destino[parte.Replace("~1", "/").Replace("~0", "~")]!;
            var resuelto = Resolver(destino, raiz, visitados, ref presupuesto, profundidad + 1);
            visitados.Remove(ruta);
            return resuelto;
        }
        if (node is JsonObject objeto)
        {
            Consumir(ref presupuesto, 2);
            var nuevo = new JsonObject();
            foreach (var (nombre, valor) in objeto)
            {
                Consumir(ref presupuesto, Encoding.UTF8.GetByteCount(JsonSerializer.Serialize(nombre)) + 2);
                nuevo[nombre] = valor is null ? null : Resolver(valor, raiz, visitados, ref presupuesto, profundidad + 1);
            }
            return nuevo;
        }
        if (node is JsonArray array)
        {
            Consumir(ref presupuesto, array.Count + 2);
            var nuevo = new JsonArray();
            foreach (var item in array) nuevo.Add(item is null ? null : Resolver(item, raiz, visitados, ref presupuesto, profundidad + 1));
            return nuevo;
        }
        Consumir(ref presupuesto, Encoding.UTF8.GetByteCount(node.ToJsonString()));
        return node.DeepClone();
    }
    private static void Consumir(ref long presupuesto, long bytes)
    {
        presupuesto -= bytes;
        ReglasRegistro.Requerir(presupuesto >= 0, "La expansion OpenAPI supera el limite de la conexion.");
    }

}
