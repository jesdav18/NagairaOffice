using System.Numerics;
using System.Text.Json;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.CatalogoGrafico.Infrastructure;

internal static class EspacioModularGlb
{
    public static JsonElement? Leer(JsonElement root, Vector3 min, Vector3 max)
    {
        if (!root.TryGetProperty("extras", out var extras) || !extras.TryGetProperty("nagairaSpace", out var space)) return null;
        if (space.GetProperty("schema").GetInt32() != 1) throw Error();
        var colliders = LeerCajas(space.GetProperty("colliders"), min, max);
        var floors = LeerCajas(space.GetProperty("floors"), min, max);
        if (colliders.Count == 0 || floors.Count == 0) throw Error();
        foreach (var floor in floors)
        {
            if (floor.Max.Y - floor.Min.Y > .3f || !colliders.Any(c => c == floor)) throw Error();
        }
        return space.Clone();
    }

    private static List<(Vector3 Min, Vector3 Max)> LeerCajas(JsonElement values, Vector3 min, Vector3 max)
    {
        if (values.ValueKind != JsonValueKind.Array || values.GetArrayLength() > 128) throw Error();
        var result = new List<(Vector3 Min, Vector3 Max)>();
        foreach (var box in values.EnumerateArray())
        {
            var a = Punto(box.GetProperty("min")); var b = Punto(box.GetProperty("max"));
            if (a.X >= b.X || a.Y >= b.Y || a.Z >= b.Z ||
                a.X < min.X - .02 || a.Y < min.Y - .02 || a.Z < min.Z - .02 ||
                b.X > max.X + .02 || b.Y > max.Y + .02 || b.Z > max.Z + .02) throw Error();
            result.Add((a, b));
        }
        return result;
    }

    private static Vector3 Punto(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 3) throw Error();
        var v = value.EnumerateArray().Select(x => x.GetSingle()).ToArray();
        if (!v.All(float.IsFinite)) throw Error();
        return new(v[0], v[1], v[2]);
    }
    private static DomainValidationException Error() => new("El espacio modular requiere cajas de colision y pisos validos dentro de su geometria.");
}
