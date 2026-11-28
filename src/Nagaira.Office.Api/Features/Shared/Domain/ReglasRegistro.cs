using System.Net.Mail;
using System.Text.Json;

namespace Nagaira.Office.Features.Shared.Domain;

public static class ReglasRegistro
{
    public static void Requerir(bool condicion, string mensaje)
    {
        if (!condicion)
        {
            throw new DomainValidationException(mensaje);
        }
    }

    public static string Texto(string? valor, string campo)
    {
        Requerir(!string.IsNullOrWhiteSpace(valor), $"{campo} es obligatorio.");
        return valor!.Trim();
    }

    public static void Identificador(Guid? valor, string campo)
    {
        Requerir(valor != Guid.Empty, $"{campo} no puede ser un UUID vacío.");
    }

    public static void Json(string? valor, string campo)
    {
        Requerir(!string.IsNullOrWhiteSpace(valor), $"{campo} es obligatorio.");

        try
        {
            using var document = JsonDocument.Parse(valor!);
            Requerir(document.RootElement.ValueKind == JsonValueKind.Object, $"{campo} debe ser un objeto JSON.");
        }
        catch (JsonException)
        {
            throw new DomainValidationException($"{campo} debe contener JSON válido.");
        }
    }

    public static void Url(string? valor, string campo)
    {
        Requerir(Uri.TryCreate(valor, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp),
            $"{campo} debe ser una URL HTTP o HTTPS absoluta.");
    }

    public static void Email(string? valor)
    {
        Requerir(MailAddress.TryCreate(valor, out var address)
            && address.Address == valor, "Email no es válido.");
    }

    public static void Cronologia(DateTimeOffset inicio, DateTimeOffset? fin, string campo)
    {
        Requerir(fin is null || fin >= inicio, $"{campo} no puede ser anterior al inicio.");
    }
}
