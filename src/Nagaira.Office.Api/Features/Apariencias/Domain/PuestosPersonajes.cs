using System.Text.Json;
using System.Text.Json.Nodes;

namespace Nagaira.Office.Features.Apariencias.Domain;

public static class PuestosPersonajes
{
    public static JsonElement Resolver(JsonElement document, IReadOnlyDictionary<Guid, Guid> saved)
    {
        var copy = JsonNode.Parse(document.GetRawText())!;
        var items = copy["instances"]!.AsArray().Select(n => n!).ToArray();
        var workplaces = items.Where(i => i["interactions"] is JsonArray actions && actions.Any(a =>
            a?["steps"] is JsonArray steps && steps.Any(s => s?["kind"]?.GetValue<string>() == "ACTOR_CLIP" && s?["clip"]?.GetValue<string>() == "work"))).ToArray();
        var valid = workplaces.Select(i => i["id"]!.GetValue<Guid>()).ToHashSet();
        var actors = items.Where(i => i["actor"] is JsonObject).ToArray();
        // Reserve explicit assignments before resolving automatic ones.
        var used = actors.Select(i => i["actor"]!["workplaceId"]?.GetValue<Guid>()).Where(p => p.HasValue).Select(p => p!.Value).ToHashSet();
        foreach (var actor in actors)
        {
            if (actor["actor"]!["workplaceId"] is not null) continue;
            var id = actor["id"]!.GetValue<Guid>();
            if (saved.TryGetValue(id, out var previous) && valid.Contains(previous) && used.Add(previous))
                actor["actor"]!["workplaceId"] = previous;
        }
        foreach (var actor in actors)
        {
            if (actor["actor"]!["workplaceId"] is not null) continue;
            double Distance(JsonNode item) => Math.Pow(item["position"]![0]!.GetValue<double>()-actor["position"]![0]!.GetValue<double>(),2)
                + Math.Pow(item["position"]![2]!.GetValue<double>()-actor["position"]![2]!.GetValue<double>(),2);
            var closest = workplaces.Where(i => !used.Contains(i["id"]!.GetValue<Guid>())).OrderBy(Distance).FirstOrDefault();
            if (closest is null) continue;
            var place = closest["id"]!.GetValue<Guid>(); used.Add(place); actor["actor"]!["workplaceId"] = place;
        }
        return JsonSerializer.SerializeToElement(copy);
    }
}
