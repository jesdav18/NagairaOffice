using System.Collections.Immutable;
using System.Text.Json;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Application;

public static class CapturaCheckpointAmbiental
{
    public static CheckpointAmbientalDurable Capturar(SesionAmbientalDurable sesion,
        IReadOnlyList<ActorAmbiental> actores, IReadOnlyList<ReservaAmbientalDurable> reservas)
    {
        var ids = actores.Select(a => a.Id).ToHashSet();
        ReglasRegistro.Requerir(ids.Count == actores.Count
            && actores.Select(a => a.InstanciaId).Distinct().Count() == actores.Count,
            "El checkpoint contiene actores duplicados.");
        ReglasRegistro.Requerir(reservas.All(r => ids.Contains(r.ActorId))
            && reservas.Select(r => r.Id).Distinct().Count() == reservas.Count
            && reservas.Select(r => (r.InstanciaObjetoId, r.Grupo, r.Plaza)).Distinct().Count() == reservas.Count,
            "Las reservas del checkpoint no son coherentes con los actores o plazas.");
        return new(sesion.Identidad, sesion.Checkpoint,
            actores.Select(a => new ActorAmbientalDurable(a.Id, a.InstanciaId, a.AgenteId, JsonSerializer.Serialize(a))).ToImmutableArray(),
            reservas.ToImmutableArray(), sesion.FechaUltimaObservacion, sesion.FechaCierre, sesion.MotivoCierre);
    }

    public static IReadOnlyList<ActorAmbiental> RestaurarActores(CheckpointAmbientalDurable checkpoint, EscenaAmbiental escena)
    {
        var actores = new List<ActorAmbiental>();
        foreach (var guardado in checkpoint.Actores)
        {
            var actor = JsonSerializer.Deserialize<ActorAmbiental>(guardado.EstadoJson)
                ?? throw new DomainValidationException("El checkpoint contiene un actor sin estado.");
            ReglasRegistro.Requerir(actor.Id == guardado.Id && actor.InstanciaId == guardado.InstanciaPersonajeId
                && actor.AgenteId == guardado.AgenteId && escena.Instancias.ContainsKey(actor.InstanciaId),
                "El actor no corresponde a la revision del checkpoint.");
            actor.Politica = escena.PoliticaPara(actor.InstanciaId);
            actores.Add(actor);
        }
        return actores;
    }
}
