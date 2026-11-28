using System.Text.Json;
using System.Text.RegularExpressions;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Apariencias.Domain;

public static class DocumentoApariencia
{
    public static void ValidarRecursos(JsonElement d, IReadOnlyDictionary<string, (string Tipo, string[] Clips)> resources)
    {
        foreach (var item in d.GetProperty("instances").EnumerateArray())
        {
            var resource = resources[item.GetProperty("resource").GetString()!];
            Exigir(resource.Tipo is "OBJETO" or "PERSONAJE", "Una instancia requiere un modelo GLB.");
            if (item.TryGetProperty("actor", out var config))
            {
                Exigir(resource.Tipo == "PERSONAJE", "Solo los personajes admiten configuracion de actor.");
                Exigir(resource.Clips.Contains(config.GetProperty("idleClip").GetString()) && resource.Clips.Contains(config.GetProperty("walkClip").GetString()), "Seleccione clips existentes para reposo y caminar.");
            }
            if (!item.TryGetProperty("interactions", out var actions)) continue;
            foreach (var action in actions.EnumerateArray())
            {
                var actor = action.GetProperty("actorResource").GetString();
                if (!string.IsNullOrEmpty(actor)) Exigir(resources[actor].Tipo == "PERSONAJE", "La accion requiere un personaje compatible.");
                foreach (var step in action.GetProperty("steps").EnumerateArray())
                {
                    var kind = step.GetProperty("kind").GetString();
                    if (kind is "WAIT" or "MOVE_LOCAL" or "SET_STATE") continue;
                    Exigir(step.TryGetProperty("clip", out var clip) && clip.ValueKind == JsonValueKind.String, "Animacion requerida.");
                    var clips = kind == "OBJECT_CLIP" ? resource.Clips : !string.IsNullOrEmpty(actor) ? resources[actor].Clips : resources.Values.Where(r => r.Tipo == "PERSONAJE").SelectMany(r => r.Clips).ToArray();
                    Exigir(clips.Contains(clip.GetString()), "La animacion no pertenece a la version del recurso.");
                }
            }
        }
        foreach (var surface in d.GetProperty("surfaces").EnumerateArray())
            if (surface.TryGetProperty("texture", out var texture)) Exigir(resources[texture.GetString()!].Tipo is "FOTO" or "TEXTURA", "Una superficie requiere una imagen.");
    }
    public static HashSet<string> Validar(JsonElement d)
    {
        try { return Revisar(d); }
        catch (Exception e) when (e is InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
        { throw new DomainValidationException("Documento de apariencia incompleto o incompatible."); }
    }
    public static void Exigir(bool condicion, string mensaje)
    { if (!condicion) throw new DomainValidationException(mensaje); }
    private static void Texto(JsonElement e, string key, int max = 150)
    { var text = e.GetProperty(key).GetString(); Exigir(!string.IsNullOrWhiteSpace(text) && text.Length <= max, "Texto invalido: " + key); }
    private static double Numero(JsonElement e, string key, double min, double max)
    { var v = e.GetProperty(key).GetDouble(); Exigir(double.IsFinite(v) && v >= min && v <= max, "Valor fuera de rango: " + key); return v; }
    private static void Vector(JsonElement e, string key, double min = -100, double max = 100)
    { var a = e.GetProperty(key); Exigir(a.GetArrayLength() == 3 && a.EnumerateArray().All(v => v.TryGetDouble(out var n) && double.IsFinite(n) && n >= min && n <= max), "Vector invalido: " + key); }
    private static void Color(JsonElement e, string key)
    { Exigir(Regex.IsMatch(e.GetProperty(key).GetString() ?? "", "^#[0-9a-fA-F]{6}$"), "Color invalido."); }
    private static HashSet<string> Revisar(JsonElement d)
    {
        Exigir(d.ValueKind == JsonValueKind.Object && d.GetRawText().Length <= 2_000_000, "Documento demasiado grande.");
        Exigir(d.GetProperty("schemaVersion").GetInt32() == 1, "Version de escena no compatible.");
        Texto(d, "name");
        var environment = d.GetProperty("environment"); Color(environment, "background"); Vector(environment, "sun");
        Exigir(environment.GetProperty("hdr").GetString() == "/scene/assets/studio_small_09.hdr", "Iluminacion no disponible.");
        Numero(environment, "exposure", .01, 10); Numero(environment, "intensity", .01, 20);
        if (environment.TryGetProperty("ambientIntensity", out _)) Numero(environment, "ambientIntensity", 0, 5);
        var camera = d.GetProperty("camera"); Vector(camera, "target"); Numero(camera, "distance", 1, 100); Numero(camera, "span", 1, 200);
        if (camera.TryGetProperty("direction", out var direction)) { Vector(camera, "direction"); Exigir(direction.EnumerateArray().Sum(v => v.GetDouble() * v.GetDouble()) >= .0001, "Direccion de camara invalida."); }
        var zoom = Numero(camera, "minZoom", .01, 100); Numero(camera, "maxZoom", zoom, 100);
        var grid = d.GetProperty("grid"); Numero(grid, "size", 1, 200); Numero(grid, "divisions", 1, 400); Color(grid, "color");
        Exigir(grid.GetProperty("divisions").TryGetInt32(out _), "Cuadricula invalida.");
        var instances = d.GetProperty("instances"); var surfaces = d.GetProperty("surfaces");
        Exigir(instances.GetArrayLength() + surfaces.GetArrayLength() <= 500, "Maximo 500 elementos.");
        var ids = new HashSet<Guid>(); var refs = new HashSet<string>();
        var agents = new HashSet<Guid>();
        var lightCount = 0;
        foreach (var item in instances.EnumerateArray().Concat(surfaces.EnumerateArray()))
        {
            Exigir(Guid.TryParse(item.GetProperty("id").GetString(), out var id) && id != Guid.Empty && ids.Add(id), "Identificador visual invalido o duplicado.");
            Texto(item, "name"); Vector(item, "position");
            if (item.TryGetProperty("cutawayNormal", out var cutaway))
            {
                Vector(item, "cutawayNormal", -1, 1);
                Exigir(cutaway[1].GetDouble() == 0 && Math.Abs(cutaway[0].GetDouble()) + Math.Abs(cutaway[2].GetDouble()) > .001, "Direccion de pared invalida.");
            }
            if (item.TryGetProperty("rotation", out _)) Numero(item, "rotation", -360000, 360000);
        }
        foreach (var item in instances.EnumerateArray())
        {
            Texto(item, "resource"); refs.Add(item.GetProperty("resource").GetString()!);
            if (item.TryGetProperty("enabled", out var enabled)) Exigir(enabled.ValueKind is JsonValueKind.True or JsonValueKind.False, "Disponibilidad invalida.");
            Numero(item, "scale", .1, 10); Numero(item, "rotation", -360000, 360000);
            if (item.TryGetProperty("control", out var control))
            {
                Texto(control, "zone", 100);
                Exigir(control.GetProperty("kind").GetString() is "light" or "blind", "Control de ambiente incompatible.");
                Exigir(control.GetProperty("active").ValueKind is JsonValueKind.True or JsonValueKind.False, "Estado de ambiente invalido.");
            }
            if (item.TryGetProperty("lights", out var lights))
            {
                Exigir(lights.ValueKind == JsonValueKind.Array && lights.GetArrayLength() <= 8, "Maximo ocho luces por objeto.");
                lightCount += lights.GetArrayLength(); Exigir(lightCount <= 24, "Maximo 24 luces por apariencia.");
                foreach (var light in lights.EnumerateArray()) { Vector(light, "position"); Vector(light, "target"); Color(light, "color"); Numero(light, "intensity", .001, 1000); Numero(light, "distance", .001, 100); Numero(light, "angle", .001, 90); }
            }
            if (item.TryGetProperty("actor", out var actorConfig))
            {
                Numero(actorConfig, "radius", .1, 1); Numero(actorConfig, "speed", .1, 3);
                if (actorConfig.TryGetProperty("jobTitle", out var jobTitle))
                    Exigir(jobTitle.ValueKind == JsonValueKind.String && jobTitle.GetString()!.Length <= 120, "El puesto debe tener hasta 120 caracteres.");
                Texto(actorConfig, "idleClip", 500); Texto(actorConfig, "walkClip", 500);
                Exigir(actorConfig.GetProperty("autonomous").ValueKind is JsonValueKind.True or JsonValueKind.False, "Autonomia invalida.");
                if (actorConfig.TryGetProperty("agentId", out var agent) && agent.ValueKind != JsonValueKind.Null)
                    Exigir(agent.TryGetGuid(out var agentId) && agentId != Guid.Empty && agents.Add(agentId), "Agente invalido o asignado a varios personajes.");
                if (actorConfig.TryGetProperty("workplaceId", out var workplace) && workplace.ValueKind != JsonValueKind.Null)
                    Exigir(workplace.TryGetGuid(out var workplaceId) && instances.EnumerateArray().Any(i => i.GetProperty("id").GetGuid() == workplaceId && workplaceId != item.GetProperty("id").GetGuid()), "Puesto inexistente.");
            }
            if (!item.TryGetProperty("interactions", out var actions)) continue;
            Exigir(actions.GetArrayLength() <= 32, "Maximo 32 acciones por objeto.");
            var actionIds = new HashSet<Guid>();
            foreach (var action in actions.EnumerateArray())
            {
                Exigir(Guid.TryParse(action.GetProperty("id").GetString(), out var id) && id != Guid.Empty && actionIds.Add(id), "Accion duplicada o invalida.");
                Texto(action, "name", 100); Texto(action, "group", 100); Vector(action, "point"); Numero(action, "orientation", -360000, 360000);
                if (action.TryGetProperty("deviceId", out var device))
                {
                    Exigir(device.TryGetGuid(out var deviceId) && instances.EnumerateArray().Any(i => i.GetProperty("id").GetGuid() == deviceId), "Dispositivo inexistente.");
                    Exigir(action.GetProperty("deviceMode").GetString() is "tv" or "play", "Modo de dispositivo invalido.");
                }
                var actor = action.GetProperty("actorResource").GetString(); if (!string.IsNullOrEmpty(actor)) refs.Add(actor);
                var conditions = action.GetProperty("conditions").EnumerateArray().Select(x => x.GetString()).ToArray();
                Exigir(conditions.Length <= 3 && conditions.Contains("SLOT_FREE") && conditions.Contains("REACHABLE") && conditions.All(x => x is "SLOT_FREE" or "REACHABLE" or "OBJECT_ENABLED"), "Condiciones incompatibles.");
                var steps = action.GetProperty("steps"); Exigir(steps.GetArrayLength() is > 0 and <= 32, "Cantidad de pasos invalida.");
                foreach (var step in steps.EnumerateArray())
                {
                    var kind = step.GetProperty("kind").GetString();
                    Exigir(kind is "WAIT" or "ACTOR_CLIP" or "OBJECT_CLIP" or "MOVE_LOCAL" or "SET_STATE", "Paso incompatible."); Numero(step, "duration", .001, 3600);
                    if (step.TryGetProperty("targetId", out var target)) Exigir(target.TryGetGuid(out var targetId) && instances.EnumerateArray().Any(i=>i.GetProperty("id").GetGuid()==targetId), "Mueble de destino inexistente.");
                    if (step.TryGetProperty("carryCup", out var carry)) Exigir(carry.ValueKind is JsonValueKind.True or JsonValueKind.False, "Estado de taza invalido.");
                    if (kind == "MOVE_LOCAL") Vector(step, "point");
                    if (kind == "SET_STATE") Exigir(step.GetProperty("open").ValueKind is JsonValueKind.True or JsonValueKind.False, "Estado de apertura invalido.");
                    if (step.TryGetProperty("offsetY", out _)) Numero(step, "offsetY", -.5, 1);
                    foreach (var flag in new[] { "loop", "hidden" })
                        if (step.TryGetProperty(flag, out var value)) Exigir(value.ValueKind is JsonValueKind.True or JsonValueKind.False, "Estado de animacion invalido.");
                }
            }
        }
        foreach (var item in surfaces.EnumerateArray())
        {
            Vector(item, "size", .01, 100); Color(item, "color"); Numero(item, "roughness", 0, 1); Numero(item, "opacity", 0, 1);
            if (item.TryGetProperty("cutawayNormal", out _)) Vector(item, "cutawayNormal", -1, 1);
            if (item.TryGetProperty("kind", out var kind)) Exigir(kind.GetString() is "floor" or "wall" or "photo", "Superficie incompatible.");
            if (item.TryGetProperty("repeat", out var repeat)) Exigir(repeat.GetArrayLength() == 2 && repeat.EnumerateArray().All(x => x.TryGetDouble(out var n) && n > 0 && n <= 100), "Repeticion invalida.");
            if (item.TryGetProperty("texture", out var texture)) { Texto(item, "texture"); refs.Add(texture.GetString()!); }
        }
        Exigir(refs.Count <= 600, "Demasiadas dependencias de recursos.");
        return refs;
    }
}
