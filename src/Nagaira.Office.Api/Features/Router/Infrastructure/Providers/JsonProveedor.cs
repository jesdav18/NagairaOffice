using System.Text.Json;
using Nagaira.Office.Features.Router.Domain;

namespace Nagaira.Office.Features.Router.Infrastructure.Providers;

public static class JsonProveedor
{
    public static JsonElement Campo(this JsonElement elemento, string nombre)
    {
        return elemento.ValueKind == JsonValueKind.Object && elemento.TryGetProperty(nombre, out var valor) ? valor : default;
    }

    public static string? Texto(this JsonElement elemento, string nombre)
    {
        var valor = elemento.Campo(nombre);
        return valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
    }

    public static long? Numero(this JsonElement elemento, string nombre)
    {
        var valor = elemento.Campo(nombre);
        return valor.ValueKind == JsonValueKind.Number && valor.TryGetInt64(out var numero) && numero >= 0 ? numero : null;
    }

    public static IEnumerable<JsonElement> Lista(this JsonElement elemento, string nombre)
    {
        var valor = elemento.Campo(nombre);
        return valor.ValueKind == JsonValueKind.Array ? valor.EnumerateArray() : [];
    }

    public static string RequerirTexto(this JsonElement elemento, string nombre)
    {
        return elemento.Texto(nombre) is { Length: > 0 } texto ? texto : throw new FalloProveedor("RESPUESTA_INVALIDA");
    }

    public static int? Entero(this JsonElement elemento, string nombre)
    {
        var numero = elemento.Numero(nombre);
        return numero is > 0 and <= int.MaxValue ? (int)numero.Value : null;
    }

    public static void RequerirLista(this JsonElement elemento, string nombre)
    {
        if (elemento.Campo(nombre).ValueKind != JsonValueKind.Array)
        {
            throw new FalloProveedor("CATALOGO_INVALIDO");
        }
    }

    public static long? Sumar(long? principal, params long?[] adicionales)
    {
        return principal.HasValue ? principal + adicionales.Sum(valor => valor ?? 0) : null;
    }
}
