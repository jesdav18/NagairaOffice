using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Application;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.IntegracionesHerramientas.Domain;

namespace Nagaira.Office.Features.IntegracionesHerramientas.Application;

public sealed record OperacionPreparada(ConfiguracionExterna Conexion, OperacionExterna Operacion,
    Guid? CredencialId, long? VersionCredencial, JsonObject Argumentos);

public static class PreparadorOperacion
{
    public static OperacionPreparada Preparar(ContextoHerramienta contexto, string moneda)
    {
        using var snapshot = JsonDocument.Parse(contexto.Configuracion);
        var conexion = snapshot.RootElement.GetProperty("conexion");
        var config = ConfiguracionExterna.Leer(conexion.GetProperty("Configuracion").GetString()!);
        using var contrato = JsonDocument.Parse(contexto.Accion.ConfiguracionOperacion);
        ReglasRegistro.Requerir(contrato.RootElement.TryGetProperty("costoMaximo", out _)
            && contrato.RootElement.TryGetProperty("moneda", out _), "Declara el costo maximo y la moneda, incluso si el costo es cero.");
        var operacion = JsonSerializer.Deserialize<OperacionExterna>(JsonOperacion.Canonico(contexto.Accion.ConfiguracionOperacion), ConfiguracionExterna.Json)!;
        ReglasRegistro.Requerir(operacion is not null && operacion.Argumentos is not null
            && operacion.CostoMaximo >= 0 && operacion.Moneda == moneda, "Configura una cota de costo y moneda compatibles.");
        ReglasRegistro.Requerir(!contexto.Accion.RequiereEntorno && contexto.Recursos.All(x => x.Recurso.EntornoEjecucionId is null),
            "Las integraciones HTTP no ejecutan entornos locales.");
        var argumentos = Vincular(contexto, operacion!);
        var ids = contexto.Recursos.Where(x => x.Recurso.CredencialId.HasValue).Select(x => x.Recurso.CredencialId!.Value).Distinct().ToArray();
        ReglasRegistro.Requerir(ids.Length <= 1, "Una peticion no puede combinar credenciales de varios recursos.");
        var credencial = conexion.TryGetProperty("CredencialId", out var id) && id.ValueKind == JsonValueKind.String ? id.GetGuid() : (Guid?)null;
        ReglasRegistro.Requerir(ids.Length == 0 || credencial is null || credencial == ids[0], "Credenciales de conexion y recurso incompatibles.");
        credencial ??= ids.Length == 1 ? ids[0] : null;
        ReglasRegistro.Requerir((config.Autenticacion == "NINGUNA") == (credencial is null), "Configura la credencial para la autenticacion elegida.");
        long? version = null;
        if (credencial.HasValue)
            version = snapshot.RootElement.GetProperty("credenciales").EnumerateArray().Single(x => x.GetProperty("Id").GetGuid() == credencial).GetProperty("Version").GetInt64();
        return new(config, operacion!, credencial, version, argumentos);
    }

    public static string? Identificador(JsonElement resultado, string? puntero)
    {
        if (string.IsNullOrEmpty(puntero)) return null;
        var valor = Puntero(resultado, puntero);
        ReglasRegistro.Requerir(valor.ValueKind is JsonValueKind.String or JsonValueKind.Number, "El identificador externo debe ser escalar.");
        return valor.ToString();
    }

    public static JsonElement Puntero(JsonElement valor, string? puntero)
    {
        if (string.IsNullOrEmpty(puntero)) return valor.Clone();
        ReglasRegistro.Requerir(puntero.StartsWith('/'), "Usa un JSON Pointer para seleccionar el resultado.");
        foreach (var parte in puntero[1..].Split('/'))
        {
            var nombre = parte.Replace("~1", "/").Replace("~0", "~");
            valor = valor.ValueKind == JsonValueKind.Array ? valor[int.Parse(nombre)] : valor.GetProperty(nombre);
        }
        return valor.Clone();
    }

    public static Uri DestinoRest(OperacionPreparada preparada)
    {
        var op = preparada.Operacion;
        ReglasRegistro.Requerir(op.Metodo is "GET" or "POST" or "PUT" or "PATCH" or "DELETE", "Metodo REST no soportado.");
        ReglasRegistro.Requerir(op.Ruta is not null, "Ruta REST obligatoria.");
        RedExterna.Ruta(RedExterna.Destino(preparada.Conexion.UrlBase), op.Ruta!);
        var ruta = Regex.Replace(op.Ruta!, "\\{([^{}]+)\\}", match =>
        {
            var nombre = match.Groups[1].Value;
            ReglasRegistro.Requerir(op.Argumentos.TryGetValue(nombre, out var vinculo) && vinculo.Origen != "PARAMETRO",
                "Los destinos de ruta deben provenir de recursos autorizados o constantes.");
            var valor = preparada.Argumentos[nombre]?.ToString() ?? "";
            ReglasRegistro.Requerir(valor.Length > 0 && valor is not "." and not ".." && !valor.Contains('/')
                && !valor.Contains('\\') && !valor.Contains('%') && !valor.Contains(':') && !valor.Contains('?') && !valor.Contains('#'), "Segmento de recurso invalido.");
            return Uri.EscapeDataString(valor);
        });
        var destino = new Uri(preparada.Conexion.UrlBase.TrimEnd('/') + "/" + ruta.TrimStart('/'));
        var query = (op.Consulta ?? []).Where(preparada.Argumentos.ContainsKey).Select(nombre => Uri.EscapeDataString(nombre) + "="
            + Uri.EscapeDataString(preparada.Argumentos[nombre]?.ToString() ?? ""));
        var texto = string.Join("&", query);
        return texto.Length == 0 ? destino : new Uri(destino.AbsoluteUri + "?" + texto);
    }

    private static JsonObject Vincular(ContextoHerramienta contexto, OperacionExterna operacion)
    {
        using var parametros = JsonDocument.Parse(contexto.Parametros);
        var resultado = new JsonObject();
        var roles = new HashSet<string>(StringComparer.Ordinal);
        var usados = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (nombre, vinculo) in operacion.Argumentos)
        {
            ReglasRegistro.Texto(nombre, "Argumento");
            JsonElement valor;
            switch (vinculo.Origen)
            {
                case "PARAMETRO":
                    if (!parametros.RootElement.TryGetProperty(vinculo.Nombre!, out valor)) continue;
                    ValidarDato(valor);
                    usados.Add(vinculo.Nombre!);
                    break;
                case "RECURSO":
                    var candidatos = contexto.Recursos.Where(x => x.Uso.Rol == vinculo.Nombre).ToArray();
                    ReglasRegistro.Requerir(candidatos.Length == 1, "Cada vinculacion requiere exactamente un recurso para su rol.");
                    var recurso = candidatos[0].Recurso;
                    valor = string.IsNullOrEmpty(vinculo.Campo) ? JsonSerializer.SerializeToElement(recurso.Localizador)
                        : Puntero(JsonSerializer.Deserialize<JsonElement>(recurso.Configuracion), vinculo.Campo);
                    roles.Add(vinculo.Nombre!);
                    break;
                case "CONSTANTE":
                    ReglasRegistro.Requerir(vinculo.Valor.HasValue, "Falta valor constante.");
                    valor = vinculo.Valor!.Value;
                    break;
                default:
                    throw new DomainValidationException("Origen de argumento no soportado.");
            }
            resultado[nombre] = JsonNode.Parse(valor.GetRawText());
        }
        ReglasRegistro.Requerir(parametros.RootElement.EnumerateObject().All(x => usados.Contains(x.Name)), "Hay parametros no vinculados a la operacion.");
        ReglasRegistro.Requerir(contexto.Recursos.All(x => roles.Contains(x.Uso.Rol)), "Hay recursos que la operacion no utiliza.");
        return resultado;
    }

    private static void ValidarDato(JsonElement valor)
    {
        if (valor.ValueKind == JsonValueKind.Object)
            foreach (var item in valor.EnumerateObject()) ValidarDato(item.Value);
        if (valor.ValueKind == JsonValueKind.Array)
            foreach (var item in valor.EnumerateArray()) ValidarDato(item);
        if (valor.ValueKind == JsonValueKind.String)
            ReglasRegistro.Requerir(!Uri.TryCreate(valor.GetString(), UriKind.Absolute, out _) && !valor.GetString()!.StartsWith("//"),
                "Las ubicaciones externas deben declararse mediante recursos.");
    }
}
