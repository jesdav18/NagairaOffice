using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.InvocacionesHerramientas.Domain;

public static class JsonOperacion
{
    public static string Canonico(string json)
    {
        using var doc = JsonDocument.Parse(json);
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
            Escribir(writer, doc.RootElement);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static string Hash(string json) => Convert.ToHexStringLower(
        SHA256.HashData(Encoding.UTF8.GetBytes(Canonico(json))));

    private static void Escribir(Utf8JsonWriter writer, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Object)
        {
            var props = value.EnumerateObject().ToArray();
            ReglasRegistro.Requerir(props.Select(p => p.Name).Distinct().Count() == props.Length,
                "No se admiten propiedades JSON duplicadas.");
            writer.WriteStartObject();
            foreach (var p in props.OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                writer.WritePropertyName(p.Name);
                Escribir(writer, p.Value);
            }
            writer.WriteEndObject();
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            writer.WriteStartArray();
            foreach (var item in value.EnumerateArray())
                Escribir(writer, item);
            writer.WriteEndArray();
        }
        else value.WriteTo(writer);
    }
}
