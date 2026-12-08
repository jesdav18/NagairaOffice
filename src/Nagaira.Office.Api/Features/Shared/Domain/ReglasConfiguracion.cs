using System.Text.Json;

namespace Nagaira.Office.Features.Shared.Domain;

public static class ReglasConfiguracion
{
    public static void JsonSeguro(string texto, string campo)
    {
        ReglasRegistro.Json(texto, campo);
        using var document = JsonDocument.Parse(texto);
        Revisar(document.RootElement);
    }

    public static void RolesRecursos(string texto, bool requiereRecurso)
    {
        JsonSeguro(texto, "RolesRecursos");
        using var documento = JsonDocument.Parse(texto);
        var roles = documento.RootElement.EnumerateObject().ToArray();
        ReglasRegistro.Requerir(!requiereRecurso || roles.Length > 0, "Define al menos un rol de recurso.");
        foreach (var rol in roles)
        {
            ReglasRegistro.Texto(rol.Name, "Rol");
            ReglasRegistro.Requerir(rol.Value.ValueKind == JsonValueKind.Object, "Cada rol debe ser un objeto.");
            ReglasRegistro.Requerir(rol.Value.TryGetProperty("modoAcceso", out var modo)
                && modo.ValueKind == JsonValueKind.String
                && modo.GetString() is "LECTURA" or "ESCRITURA" or "LECTURA_ESCRITURA", "Modo de acceso del rol invalido.");
            ReglasRegistro.Requerir(rol.Value.TryGetProperty("tipos", out var tipos)
                && tipos.ValueKind == JsonValueKind.Array && tipos.GetArrayLength() > 0
                && tipos.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(x.GetString())),
                "Indica los tipos compatibles del rol.");
        }
    }

    private static void Revisar(JsonElement valor)
    {
        if (valor.ValueKind == JsonValueKind.Object)
        {
            foreach (var propiedad in valor.EnumerateObject())
            {
                var nombre = propiedad.Name.Replace("_", "").Replace("-", "").ToLowerInvariant();
                ReglasRegistro.Requerir(nombre is not ("password" or "apikey" or "authorization" or "accesstoken" or "refreshtoken" or "clientsecret" or "secret"),
                    "Utiliza referencias a credenciales; la configuracion no admite secretos.");
                Revisar(propiedad.Value);
            }
        }
        else if (valor.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in valor.EnumerateArray())
            {
                Revisar(item);
            }
        }
        else if (valor.ValueKind == JsonValueKind.String && Uri.TryCreate(valor.GetString(), UriKind.Absolute, out var uri))
        {
            ReglasRegistro.Requerir(string.IsNullOrEmpty(uri.UserInfo), "Una URL no puede contener credenciales.");
        }
    }

    public static void Localizador(string valor)
    {
        if (Uri.TryCreate(valor, UriKind.Absolute, out var uri))
        {
            ReglasRegistro.Requerir(string.IsNullOrEmpty(uri.UserInfo) && string.IsNullOrEmpty(uri.Query) && string.IsNullOrEmpty(uri.Fragment),
                "El localizador no admite credenciales, query ni fragmentos.");
        }
    }
}
