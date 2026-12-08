using System.Text.Json;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Domain;

public static class EsquemaHerramienta
{
    private static readonly HashSet<string> Palabras = new(StringComparer.Ordinal)
    {
        "type", "properties", "required", "additionalProperties", "items", "enum",
        "minimum", "maximum", "minLength", "maxLength", "minItems", "maxItems", "title", "description", "$schema", "default", "examples", "format", "deprecated", "readOnly", "writeOnly"
    };

    public static void ValidarDefinicion(string esquema)
    {
        using var schema = JsonDocument.Parse(JsonOperacion.Canonico(esquema));
        ValidarContrato(schema.RootElement);
    }

    public static void Validar(string esquema, string valor)
    {
        using var schema = JsonDocument.Parse(JsonOperacion.Canonico(esquema));
        using var data = JsonDocument.Parse(JsonOperacion.Canonico(valor));
        ValidarContrato(schema.RootElement);
        Comparar(schema.RootElement, data.RootElement);
    }

    private static void ValidarContrato(JsonElement schema)
    {
        Exigir(schema.ValueKind == JsonValueKind.Object);
        foreach (var p in schema.EnumerateObject())
        {
            ReglasRegistro.Requerir(Palabras.Contains(p.Name), "Palabra de esquema no soportada: " + p.Name);
            if (p.Name == "properties")
                foreach (var child in p.Value.EnumerateObject()) ValidarContrato(child.Value);
            if (p.Name == "items") ValidarContrato(p.Value);
            if (p.Name == "additionalProperties") Exigir(p.Value.ValueKind is JsonValueKind.True or JsonValueKind.False);
            if (p.Name == "type") Exigir(p.Value.GetString() is "object" or "array" or "string" or "integer" or "number" or "boolean" or "null");
        }
    }

    private static void Comparar(JsonElement schema, JsonElement data)
    {
        if (schema.TryGetProperty("type", out var tipo))
            Exigir(tipo.GetString() switch
            {
                "object" => data.ValueKind == JsonValueKind.Object,
                "array" => data.ValueKind == JsonValueKind.Array,
                "string" => data.ValueKind == JsonValueKind.String,
                "integer" => data.ValueKind == JsonValueKind.Number && data.TryGetDecimal(out var n) && decimal.Truncate(n) == n,
                "number" => data.ValueKind == JsonValueKind.Number,
                "boolean" => data.ValueKind is JsonValueKind.True or JsonValueKind.False,
                "null" => data.ValueKind == JsonValueKind.Null,
                _ => false
            });
        if (schema.TryGetProperty("enum", out var values))
            Exigir(values.EnumerateArray().Any(v => JsonElement.DeepEquals(v, data)));
        if (data.ValueKind == JsonValueKind.Object)
        {
            if (schema.TryGetProperty("required", out var required))
                foreach (var p in required.EnumerateArray()) Exigir(data.TryGetProperty(p.GetString()!, out _));
            schema.TryGetProperty("properties", out var props);
            foreach (var p in data.EnumerateObject())
            {
                if (props.ValueKind == JsonValueKind.Object && props.TryGetProperty(p.Name, out var child))
                    Comparar(child, p.Value);
                else if (schema.TryGetProperty("additionalProperties", out var extra)) Exigir(extra.GetBoolean());
            }
        }
        if (data.ValueKind == JsonValueKind.Array)
        {
            Limites(schema, data.GetArrayLength(), "minItems", "maxItems");
            if (schema.TryGetProperty("items", out var items))
                foreach (var item in data.EnumerateArray()) Comparar(items, item);
        }
        if (data.ValueKind == JsonValueKind.String) Limites(schema, data.GetString()!.Length, "minLength", "maxLength");
        if (data.ValueKind == JsonValueKind.Number) Limites(schema, data.GetDecimal(), "minimum", "maximum");
    }

    private static void Limites(JsonElement schema, decimal value, string min, string max)
    {
        if (schema.TryGetProperty(min, out var lower)) Exigir(value >= lower.GetDecimal());
        if (schema.TryGetProperty(max, out var upper)) Exigir(value <= upper.GetDecimal());
    }

    private static void Exigir(bool condition) => ReglasRegistro.Requerir(condition, "El JSON no cumple el contrato de la herramienta.");
}
