using System.Text.Json;

namespace Nagaira.Office.Features.Ambiente.Domain;

public static class ProyeccionObjetosAmbientales
{
    public static IReadOnlyList<ObjetoAnimado> Obtener(EscenaAmbiental escena, IReadOnlyList<ActorAmbiental> actores)
    {
        var objetos = new List<ObjetoAnimado>();
        foreach (var actor in actores)
        {
            if (!actor.ObjetoId.HasValue || !escena.Instancias.TryGetValue(actor.ObjetoId.Value, out var instancia)
                || !instancia.TryGetProperty("interactions", out var acciones))
            {
                continue;
            }
            var accion = acciones.EnumerateArray().FirstOrDefault(a => a.GetProperty("id").GetGuid() == actor.AccionId);
            if (actor.ClipObjeto.Length > 0)
            {
                objetos.Add(new(actor.ObjetoId.Value, actor.ClipObjeto, actor.Abierto));
            }
            else if (accion.ValueKind == JsonValueKind.Object
                && accion.GetProperty("steps").EnumerateArray().Any(p => p.GetProperty("kind").GetString() == "SET_STATE"))
            {
                objetos.Add(new(actor.ObjetoId.Value, string.Empty, actor.Abierto));
            }
            if (accion.ValueKind == JsonValueKind.Object && actor.Estado == "INTERACTUANDO"
                && accion.TryGetProperty("deviceId", out var dispositivo))
            {
                objetos.Add(new(dispositivo.GetGuid(), string.Empty, true, accion.GetProperty("deviceMode").GetString()));
            }
        }
        return objetos;
    }
}
