using System.Text.Json;
using System.Text.Json.Serialization;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentRuntime.Domain;

public sealed record DecisionHerramientaRuntime(string Accion, Guid AccionId, Guid? EntornoId,
    JsonElement Parametros, RecursoInvocado[] Recursos);

public static class DecisionRuntime
{
    public static DecisionHerramientaRuntime? Leer(string texto, string? entradaPersistida = null)
    {
        using var doc = JsonDocument.Parse(JsonOperacion.Canonico(texto));
        if (doc.RootElement.GetProperty("accion").GetString() != "herramienta")
        {
            ReglasDecision.Leer(texto);
            return null;
        }
        if (doc.RootElement.TryGetProperty("referencia", out _))
            return ResolverReferenciaRuntime.Resolver(doc.RootElement, entradaPersistida);
        var decision = JsonSerializer.Deserialize<DecisionHerramientaRuntime>(texto,
            new JsonSerializerOptions(JsonSerializerDefaults.Web) { UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow });
        ReglasRegistro.Requerir(decision is not null && decision.AccionId != Guid.Empty
            && decision.Parametros.ValueKind == JsonValueKind.Object && decision.Recursos is not null,
            "La accion de herramienta requiere accionId, parametros y recursos.");
        ReglasRegistro.Requerir(decision!.Recursos!.All(x => x is not null && x.RecursoId != Guid.Empty
            && !string.IsNullOrWhiteSpace(x.Rol) && x.ModoAcceso is "LECTURA" or "ESCRITURA" or "LECTURA_ESCRITURA"),
            "El recurso requiere identidad, rol y modo de acceso validos.");
        return decision;
    }
}
