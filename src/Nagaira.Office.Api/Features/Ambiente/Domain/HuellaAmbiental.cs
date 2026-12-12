using System.Security.Cryptography;
using System.Text.Json;

namespace Nagaira.Office.Features.Ambiente.Domain;

public static class HuellaAmbiental
{
    public static string Calcular(string escena)
    {
        using var documento = JsonDocument.Parse(escena);
        using var memoria = new MemoryStream();
        using (var escritor = new Utf8JsonWriter(memoria))
        {
            EscribirOrdenado(escritor, documento.RootElement);
        }
        return Convert.ToHexString(SHA256.HashData(memoria.ToArray()));
    }

    private static void EscribirOrdenado(Utf8JsonWriter escritor, JsonElement elemento)
    {
        if (elemento.ValueKind == JsonValueKind.Object)
        {
            escritor.WriteStartObject();
            foreach (var propiedad in elemento.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                escritor.WritePropertyName(propiedad.Name);
                EscribirOrdenado(escritor, propiedad.Value);
            }
            escritor.WriteEndObject();
        }
        else if (elemento.ValueKind == JsonValueKind.Array)
        {
            escritor.WriteStartArray();
            foreach (var valor in elemento.EnumerateArray())
            {
                EscribirOrdenado(escritor, valor);
            }
            escritor.WriteEndArray();
        }
        else
        {
            elemento.WriteTo(escritor);
        }
    }

}
