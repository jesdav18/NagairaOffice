using System.Text.Json;
using System.Text.Json.Nodes;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentRuntime.Domain;

public static class ResolverReferenciaRuntime
{
    public static DecisionHerramientaRuntime Resolver(JsonElement decision, string? entrada)
    {
        ReglasRegistro.Requerir(entrada is not null, "Falta el catalogo persistido de este ciclo.");
        using var contexto = JsonDocument.Parse(entrada!);
        var referencia = decision.GetProperty("referencia").GetString();
        var opciones = contexto.RootElement.GetProperty("herramientas").EnumerateArray()
            .Where(x => x.TryGetProperty("referencia", out var r) && r.GetString() == referencia).ToArray();
        ReglasRegistro.Requerir(opciones.Length == 1, "La referencia no pertenece a tus herramientas de este ciclo.");
        ReglasRegistro.Requerir(decision.EnumerateObject().All(x => x.Name is "accion" or "referencia" or "parametros" or "seleccion"),
            "Usa referencia, parametros y seleccion; el servidor resuelve los identificadores.");
        var opcion = opciones[0];
        var parametros = JsonNode.Parse(decision.GetProperty("parametros").GetRawText()) as JsonObject;
        ReglasRegistro.Requerir(parametros is not null, "parametros debe ser un objeto.");
        var seleccion = decision.TryGetProperty("seleccion", out var s) ? s : default;
        ReglasRegistro.Requerir(seleccion.ValueKind is JsonValueKind.Undefined or JsonValueKind.Object,
            "seleccion debe contener referencias por rol.");
        var recursos = new List<RecursoInvocado>();
        var roles = opcion.GetProperty("recursosPorRol").EnumerateArray().ToArray();
        if (seleccion.ValueKind == JsonValueKind.Object)
            ReglasRegistro.Requerir(seleccion.EnumerateObject().All(x => roles.Any(r => r.GetProperty("rol").GetString() == x.Name)),
                "La seleccion contiene un rol que no pertenece a esta herramienta.");
        foreach (var rol in roles)
        {
            var nombre = rol.GetProperty("rol").GetString()!;
            var candidatos = rol.GetProperty("recursos").EnumerateArray().ToArray();
            if (seleccion.ValueKind == JsonValueKind.Object && seleccion.TryGetProperty(nombre, out var elegido))
                candidatos = candidatos.Where(x => x.GetProperty("referencia").GetString() == elegido.GetString()).ToArray();
            ReglasRegistro.Requerir(candidatos.Length == 1, $"Selecciona una referencia autorizada para el rol {nombre}; no se puede resolver de forma unica.");
            var recurso = candidatos[0];
            var id = recurso.GetProperty("recursoId").GetGuid();
            recursos.Add(new(id, nombre, recurso.GetProperty("modoAcceso").GetString()!));
            if (opcion.TryGetProperty("adaptador", out var adaptador) && adaptador.GetString() == "DOCKER")
            {
                var propiedad = nombre switch { "espacio" => "recursoId", "repositorio" => "repositorioId", _ => null };
                if (propiedad is not null)
                {
                    ReglasRegistro.Requerir(!parametros!.ContainsKey(propiedad),
                        $"Omite {propiedad}: el servidor lo completa con el recurso seleccionado.");
                    parametros[propiedad] = id;
                }
            }
        }
        var entorno = opcion.GetProperty("entornoId");
        return new("herramienta", opcion.GetProperty("accionId").GetGuid(),
            entorno.ValueKind == JsonValueKind.Null ? null : entorno.GetGuid(),
            JsonSerializer.SerializeToElement(parametros), recursos.ToArray());
    }
}
