using System.Text.Json;
using System.Text.Json.Serialization;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentRuntime.Domain;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConsultaContexto(string Accion, Guid ArchivoId, int Desde, long MaxTokens,
    string? Buscar = null)
{
    public static ConsultaContexto? Leer(string texto)
    {
        using var documento = JsonDocument.Parse(texto);
        if (documento.RootElement.GetProperty("accion").GetString() != "consultar_contexto")
        {
            return null;
        }

        var consulta = JsonSerializer.Deserialize<ConsultaContexto>(texto,
            new JsonSerializerOptions(JsonSerializerDefaults.Web))!;
        ReglasRegistro.Identificador(consulta.ArchivoId, nameof(ArchivoId));
        ReglasRegistro.Requerir(consulta.Desde >= 0 && consulta.MaxTokens > 0,
            "La consulta requiere desde no negativo y maxTokens positivo.");
        ReglasRegistro.Requerir(consulta.Buscar is null || !string.IsNullOrWhiteSpace(consulta.Buscar),
            "La busqueda no puede estar vacia.");
        return consulta;
    }
}
