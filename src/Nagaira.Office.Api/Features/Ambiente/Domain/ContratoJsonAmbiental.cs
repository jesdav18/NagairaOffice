using System.Text.Json;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Domain;

public static class ContratoJsonAmbiental
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    public static T? Leer<T>(string? contenido) where T : class
    {
        if (contenido is null)
        {
            return null;
        }
        try
        {
            return JsonSerializer.Deserialize<T>(contenido, Opciones)
                ?? throw new DomainValidationException("La configuracion debe ser un objeto.");
        }
        catch (JsonException)
        {
            throw new DomainValidationException("La configuracion contiene campos ausentes, desconocidos o de tipo incorrecto.");
        }
    }

    public static string? Escribir<T>(T? contenido) where T : class
    {
        return contenido is null ? null : JsonSerializer.Serialize(contenido, Opciones);
    }
}
