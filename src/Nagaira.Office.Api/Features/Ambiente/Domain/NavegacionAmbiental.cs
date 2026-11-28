using System.Text.Json;

namespace Nagaira.Office.Features.Ambiente.Domain;

public sealed class NavegacionAmbiental(EscenaAmbiental escena)
{
    private const double Celda = .25;
    private static bool Dentro(Punto p, Punto center, double rotation, double minX, double maxX, double minZ, double maxZ, double margen)
    {
        var angle = rotation * Math.PI / 180; var dx = p.X - center.X; var dz = p.Z - center.Z;
        var x = dx * Math.Cos(angle) - dz * Math.Sin(angle); var z = dx * Math.Sin(angle) + dz * Math.Cos(angle);
        return x >= minX - margen && x <= maxX + margen && z >= minZ - margen && z <= maxZ + margen;
    }
    public bool Libre(Punto p, double radio, Guid actor, IReadOnlyList<ActorAmbiental> actores, Guid? pasoAbierto = null)
    {
        if (Math.Abs(p.X) > 100 || Math.Abs(p.Z) > 100) return false;
        var suelo = false;
        foreach (var surface in escena.Documento.GetProperty("surfaces").EnumerateArray())
        {
            var size = Punto.Leer(surface.GetProperty("size")); var pos = Punto.Leer(surface.GetProperty("position"));
            var rot = surface.TryGetProperty("rotation", out var r) ? r.GetDouble() : 0;
            if (surface.TryGetProperty("kind", out var kind) && kind.GetString() == "photo") continue;
            if (size.Y <= .3 && Math.Abs(pos.Y + size.Y / 2 - p.Y) < .25)
            { if (Dentro(p, pos, rot, -size.X / 2, size.X / 2, -size.Z / 2, size.Z / 2, -radio)) suelo = true; }
            else if (pos.Y + size.Y / 2 > p.Y + .15 && pos.Y - size.Y / 2 < p.Y + 1.7 && Dentro(p, pos, rot, -size.X / 2, size.X / 2, -size.Z / 2, size.Z / 2, radio)) return false;
        }
        foreach (var (id, item) in escena.Instancias)
        {
            if (id == pasoAbierto || escena.Personaje(item)) continue;
            var resource = escena.Recurso(item);
            if (!resource.TryGetProperty("bounds", out var bounds)) continue;
            var pivot = Punto.Leer(resource.GetProperty("pivot"));
            var scale = item.GetProperty("scale").GetDouble(); var pos = Punto.Leer(item.GetProperty("position"));
            var rotation = item.GetProperty("rotation").GetDouble();
            var boxes = new[] { bounds }.AsEnumerable();
            if (resource.TryGetProperty("space", out var space))
            {
                boxes = space.GetProperty("colliders").EnumerateArray();
                foreach (var floor in space.GetProperty("floors").EnumerateArray())
                {
                    var a = Punto.Leer(floor.GetProperty("min")); var b = Punto.Leer(floor.GetProperty("max"));
                    if (Math.Abs(pos.Y + (b.Y - pivot.Y) * scale - p.Y) < .25 &&
                        Dentro(p, pos, rotation, (a.X - pivot.X) * scale, (b.X - pivot.X) * scale, (a.Z - pivot.Z) * scale, (b.Z - pivot.Z) * scale, 0)) suelo = true;
                }
            }
            foreach (var box in boxes)
            {
                var min = Punto.Leer(box.GetProperty("min")); var max = Punto.Leer(box.GetProperty("max"));
                if (pos.Y + (max.Y - pivot.Y) * scale <= p.Y + .15 || pos.Y + (min.Y - pivot.Y) * scale >= p.Y + 1.7) continue;
                if (Dentro(p, pos, rotation, (min.X - pivot.X) * scale, (max.X - pivot.X) * scale, (min.Z - pivot.Z) * scale, (max.Z - pivot.Z) * scale, radio)) return false;
            }
        }
        return suelo && actores.All(other => other.Id == actor || Math.Abs(other.Posicion.Y - p.Y) > .5 || other.Posicion.Distancia(p) >= other.Radio + radio);
    }
    public List<Punto> Ruta(Punto inicio, Punto fin, ActorAmbiental actor, IReadOnlyList<ActorAmbiental> actores, Guid? pasoAbierto = null)
    {
        if (!Libre(fin, actor.Radio, actor.Id, actores, pasoAbierto) || Math.Abs(inicio.Y - fin.Y) > .25) return [];
        var start = ((int)Math.Round(inicio.X / Celda), (int)Math.Round(inicio.Z / Celda));
        var goal = ((int)Math.Round(fin.X / Celda), (int)Math.Round(fin.Z / Celda));
        var queue = new PriorityQueue<(int, int), double>(); queue.Enqueue(start, 0);
        var parents = new Dictionary<(int, int), (int, int)>(); var costs = new Dictionary<(int, int), double> { [start] = 0 };
        var closed = new HashSet<(int, int)>();
        var offsets = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) };
        while (queue.Count > 0 && closed.Count < 12000)
        {
            var current = queue.Dequeue(); if (!closed.Add(current)) continue;
            if (current == goal)
            {
                var path = new List<Punto> { fin }; var cursor = current;
                while (cursor != start) { path.Add(new(cursor.Item1 * Celda, inicio.Y, cursor.Item2 * Celda)); cursor = parents[cursor]; }
                path.Reverse();
                // Remove grid zigzags only when the whole segment clears obstacles.
                var smooth = new List<Punto>(); var anchor = inicio; var index = 0;
                while (index < path.Count)
                {
                    var farthest = index;
                    for (var candidate = index + 1; candidate < path.Count; candidate++)
                    {
                        var end = path[candidate]; var length = anchor.Distancia(end);
                        var samples = Math.Max(1, (int)Math.Ceiling(length / .05)); var clear = true;
                        for (var sample = 1; sample <= samples; sample++)
                        {
                            var t = (double)sample / samples;
                            if (!Libre(new(anchor.X+(end.X-anchor.X)*t,anchor.Y,anchor.Z+(end.Z-anchor.Z)*t),actor.Radio,actor.Id,actores,pasoAbierto)) {clear=false;break;}
                        }
                        if (!clear) break;
                        farthest = candidate;
                    }
                    anchor = path[farthest]; smooth.Add(anchor); index = farthest + 1;
                }
                return smooth;
            }
            foreach (var (dx, dz) in offsets)
            {
                var next = (current.Item1 + dx, current.Item2 + dz);
                if (closed.Contains(next) || !Libre(new(next.Item1 * Celda, inicio.Y, next.Item2 * Celda), actor.Radio, actor.Id, actores, pasoAbierto)) continue;
                var cost = costs[current] + 1;
                if (costs.TryGetValue(next, out var old) && old <= cost) continue;
                costs[next] = cost; parents[next] = current;
                queue.Enqueue(next, cost + Math.Abs(goal.Item1 - next.Item1) + Math.Abs(goal.Item2 - next.Item2));
            }
        }
        return [];
    }
}
