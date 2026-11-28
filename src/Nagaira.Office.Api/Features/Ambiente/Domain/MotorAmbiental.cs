using System.Text.Json;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Domain;

public sealed class MotorAmbiental
{
    public List<ActorAmbiental> Crear(EscenaAmbiental escena, DateTimeOffset now)
    {
        var actors = new List<ActorAmbiental>();
        foreach (var (id, item) in escena.Instancias.Where(pair => escena.Personaje(pair.Value)))
        {
            if (actors.Count >= escena.Configuracion.MaximoPersonajes) throw new DomainValidationException("Se alcanzo el limite de personajes configurado para esta oficina.");
            var actor = new ActorAmbiental { Politica = escena.PoliticaPara(id), InstanciaId = id, Nombre = item.GetProperty("name").GetString()!, Posicion = Punto.Leer(item.GetProperty("position")), Orientacion = item.GetProperty("rotation").GetDouble(), Actualizado = now, Hasta = now };
            if (item.TryGetProperty("actor", out var config))
            {
                actor.AgenteId = config.TryGetProperty("agentId", out var agent) && agent.ValueKind == JsonValueKind.String ? agent.GetGuid() : null;
                actor.PuestoId = config.TryGetProperty("workplaceId", out var workplace) && workplace.ValueKind == JsonValueKind.String ? workplace.GetGuid() : null;
                actor.Radio = config.GetProperty("radius").GetDouble(); actor.Velocidad = config.GetProperty("speed").GetDouble();
                actor.Reposo = config.GetProperty("idleClip").GetString()!; actor.Caminar = config.GetProperty("walkClip").GetString()!; actor.Autonomo = config.GetProperty("autonomous").GetBoolean();
            }
            actor.Clip = actor.Reposo;
            actor.Origen = actor.Posicion;
            if (string.IsNullOrEmpty(actor.Reposo) || string.IsNullOrEmpty(actor.Caminar)) throw new DomainValidationException("Configure las animaciones de reposo y caminar de " + actor.Nombre + " antes de iniciar.");
            if (!new NavegacionAmbiental(escena).Libre(actor.Posicion, actor.Radio, actor.Id, actors)) throw new DomainValidationException("El personaje " + actor.Nombre + " necesita un puesto inicial transitable, libre y sobre un piso.");
            actors.Add(actor);
        }
        if (actors.Count == 0) throw new DomainValidationException("Importe y coloque al menos un personaje antes de iniciar el ambiente.");
        return actors;
    }
    public void Cancelar(ActorAmbiental actor, DateTimeOffset now, string detalle)
    {
        actor.EsperaObjeto = null; actor.EsperaAccion = null;
        actor.LlevaTaza = false; actor.Oculto = false; actor.DesplazamientoY = 0; actor.Bucle = true;
        if (actor.Abierto && actor.Aproximacion is { } salida && actor.Posicion.Distancia(salida) > .05)
        {
            actor.Saliendo = true; actor.Ruta = [salida]; actor.Clip = actor.Caminar;
            actor.Estado = "CAMINANDO"; actor.Detalle = "Saliendo del puesto";
            actor.Limite = now.AddSeconds(actor.Politica.LimiteSalidaSegundos); return;
        }
        actor.DestinoPasoId = null; actor.Saliendo = false; actor.Aproximacion = null; actor.Regresar = actor.Politica.RegresarAlPuesto && actor.PuestoId.HasValue && actor.ObjetoId != actor.PuestoId; actor.VolverInicio = actor.Politica.VolverAlOrigen;
        actor.ObjetoId = null; actor.AccionId = null; actor.Grupo = ""; actor.Ruta.Clear(); actor.Paso = -1; actor.Abierto = false;
        actor.Estado = "EN_REPOSO"; actor.Clip = actor.Reposo; actor.ClipObjeto = ""; actor.Hasta = now.AddSeconds(actor.Politica.PausaEntreActividadesSegundos); actor.Detalle = detalle;
    }
    private static JsonElement? Accion(EscenaAmbiental escena, ActorAmbiental actor)
    {
        if (!actor.ObjetoId.HasValue || !escena.Instancias.TryGetValue(actor.ObjetoId.Value, out var item) || !item.TryGetProperty("interactions", out var actions)) return null;
        foreach (var action in actions.EnumerateArray()) if (action.GetProperty("id").GetGuid() == actor.AccionId) return action;
        return null;
    }
    public void Ordenar(EscenaAmbiental escena, List<ActorAmbiental> actores, OrdenAmbiental orden, DateTimeOffset now)
    {
        var actor = actores.SingleOrDefault(a => a.InstanciaId == orden.PersonajeId) ?? throw new DomainValidationException("Personaje fuera de la sesion.");
        actor.Politica = escena.PoliticaPara(actor.InstanciaId);
        actor.Actualizado = now; // A new command must not consume time from before it was issued.
        if (orden.Cancelar) { Cancelar(actor, now, "Actividad cancelada"); return; }

        if (!orden.ObjetoId.HasValue || !orden.AccionId.HasValue) throw new DomainValidationException("Seleccione una actividad.");
        if (!escena.Instancias.TryGetValue(orden.ObjetoId.Value, out var requestedTarget) || !requestedTarget.TryGetProperty("interactions", out var requestedActions)) throw new DomainValidationException("Actividad inexistente.");
        var requested = requestedActions.EnumerateArray().FirstOrDefault(a => a.GetProperty("id").GetGuid() == orden.AccionId);
        if (requested.ValueKind != JsonValueKind.Object || !Compatible(escena, actor, requested)) throw new DomainConflictException("Esta actividad no está disponible para el personaje.");
        Cancelar(actor, now, "Cambiando de actividad");
        if (actor.Saliendo) {
            actor.EsperaObjeto = orden.ObjetoId; actor.EsperaAccion = orden.AccionId;
            actor.EsperaHasta = now.AddSeconds(actor.Politica.LimiteSalidaSegundos + actor.Politica.EsperaLugarSegundos);
            return;
        }
        if (!Intentar(escena, actores, actor, orden.ObjetoId.Value, orden.AccionId.Value, now))
        {
            if (!escena.Instancias.TryGetValue(orden.ObjetoId.Value, out var target) || !target.TryGetProperty("interactions", out var actions)) throw new DomainValidationException("Actividad inexistente.");
            var action = actions.EnumerateArray().FirstOrDefault(a => a.GetProperty("id").GetGuid() == orden.AccionId);
            if (action.ValueKind != JsonValueKind.Object || !Compatible(escena, actor, action)) throw new DomainConflictException("El personaje no tiene las animaciones de esta actividad.");
            actor.EsperaObjeto = orden.ObjetoId; actor.EsperaAccion = orden.AccionId; actor.EsperaHasta = now.AddSeconds(actor.Politica.EsperaLugarSegundos);
            actor.Estado = "ESPERANDO"; actor.Clip = actor.Reposo; actor.Bucle = true; actor.Detalle = "Esperando un lugar y recorrido disponibles";
        }
    }
    private static bool Compatible(EscenaAmbiental escena, ActorAmbiental actor, JsonElement action)
    {
        if (action.TryGetProperty("routineId", out var routine) && !actor.Politica.Actividades.Any(a => a.RutinaId == routine.GetGuid() && a.Habilitada)) return false;
        var required = action.GetProperty("actorResource").GetString();
        if (!string.IsNullOrEmpty(required) && escena.Instancias[actor.InstanciaId].GetProperty("resource").GetString() != required) return false;
        var resource = escena.Recurso(escena.Instancias[actor.InstanciaId]);
        var clips = resource.TryGetProperty("clips", out var values) ? values.EnumerateArray().Select(c => c.GetString()).ToHashSet() : [];
        return action.GetProperty("steps").EnumerateArray().All(s => s.GetProperty("kind").GetString() != "ACTOR_CLIP" || clips.Contains(s.GetProperty("clip").GetString()));
    }
    private bool Intentar(EscenaAmbiental escena, List<ActorAmbiental> actores, ActorAmbiental actor, Guid objetoId, Guid accionId, DateTimeOffset now)
    {
        if (!escena.Instancias.TryGetValue(objetoId, out var item) || !item.TryGetProperty("interactions", out var actions)) return false;
        if (item.TryGetProperty("enabled", out var enabled) && !enabled.GetBoolean()) return false;
        var action = actions.EnumerateArray().FirstOrDefault(a => a.GetProperty("id").GetGuid() == accionId);
        if (action.ValueKind != JsonValueKind.Object) return false;
        if (!Compatible(escena, actor, action)) return false;
        if (action.TryGetProperty("deviceId", out var device) && actores.Any(a => a.Id != actor.Id && Accion(escena, a) is { } other && other.TryGetProperty("deviceId", out var otherDevice) && otherDevice.GetGuid() == device.GetGuid())) return false;
        var requiredPlaces = Places(action, objetoId);
        if (actores.Any(other => other.Id != actor.Id && other.ObjetoId is { } otherId && Accion(escena, other) is { } otherAction && requiredPlaces.Overlaps(Places(otherAction, otherId)))) return false;
        var group = action.GetProperty("group").GetString()!;
        if (actores.Any(a => a.Id != actor.Id && a.ObjetoId == objetoId && (a.Grupo == group || TieneClipObjeto(action) || Accion(escena, a) is { } other && TieneClipObjeto(other)))) return false;
        var target = escena.Local(item, Punto.Leer(action.GetProperty("point")));
        var route = new NavegacionAmbiental(escena).Ruta(actor.Posicion, target, actor, actores);
        if (route.Count == 0) return false;
        actor.ObjetoId = objetoId; actor.DestinoPasoId = objetoId; actor.AccionId = accionId; actor.Grupo = group; actor.Ruta = route; actor.Paso = -1;
        actor.Aproximacion = target; actor.Saliendo = false; actor.Regresar = false; actor.Bucle = true;
        actor.VolverInicio = false;
        actor.EsperaObjeto = null; actor.EsperaAccion = null;
        actor.Estado = "CAMINANDO"; actor.Clip = actor.Caminar; actor.Detalle = action.GetProperty("name").GetString()!;
        actor.Limite = now.AddSeconds(actor.Politica.MargenActividadSegundos + action.GetProperty("steps").EnumerateArray().Sum(s => s.GetProperty("duration").GetDouble())); actor.Hasta = now; return true;
    }
    private static HashSet<Guid> Places(JsonElement action, Guid owner) => action.GetProperty("steps").EnumerateArray()
        .Where(step => step.TryGetProperty("targetId", out _)).Select(step => step.GetProperty("targetId").GetGuid()).Append(owner).ToHashSet();
    private static bool EsTrabajo(JsonElement action) => action.TryGetProperty("activityType", out var type) && type.GetString() == "TRABAJO";
    private static double OrdenActividad(JsonElement action, PoliticaAmbiental policy)
    {
        var rule = action.TryGetProperty("routineId", out var id) ? policy.Actividades.FirstOrDefault(a => a.RutinaId == id.GetGuid()) : null;
        if (rule is null || !rule.Habilitada) return double.PositiveInfinity;
        return policy.EstrategiaSeleccion == "PRIORIDAD" ? rule.Prioridad : -Math.Log(1 - Random.Shared.NextDouble()) / rule.PesoSeleccion;
    }
    private static bool TieneClipObjeto(JsonElement action) => action.GetProperty("steps").EnumerateArray().Any(s => s.GetProperty("kind").GetString() is "OBJECT_CLIP" or "MOVE_LOCAL" or "SET_STATE");
    public IReadOnlyList<ObjetoAnimado> Avanzar(EscenaAmbiental escena, List<ActorAmbiental> actores, DateTimeOffset now, IReadOnlyList<EstadoAgente>? agentes = null, List<PasoAmbiental>? secuencia = null)
    {
        var nav = new NavegacionAmbiental(escena);
        // Replay elapsed simulation time, including transitions, rather than losing
        // time on slow requests or advancing only one interaction step per response.
        var cursor = actores.Count == 0 ? now : actores.Min(a => a.Actualizado);
        if (cursor < now.AddSeconds(-45)) cursor = now.AddSeconds(-45);
        while (cursor < now)
        {
            cursor = cursor.AddMilliseconds(100);
            if (cursor >= now) break;
            var intermediate = AvanzarPaso(escena, actores, cursor, agentes, nav);
            secuencia?.Add(new(cursor, actores.Select(a => a.CopiarCuadro()).ToArray(), intermediate));
        }
        var result = AvanzarPaso(escena, actores, now, agentes, nav);
        secuencia?.Add(new(now, actores.Select(a => a.CopiarCuadro()).ToArray(), result));
        return result;
    }
    private IReadOnlyList<ObjetoAnimado> AvanzarPaso(EscenaAmbiental escena, List<ActorAmbiental> actores, DateTimeOffset now, IReadOnlyList<EstadoAgente>? agentes, NavegacionAmbiental nav)
    {
        var objects = new List<ObjetoAnimado>();
        foreach (var actor in actores)
        {
            if (actor.Actualizado > now) continue;
            var delta = Math.Clamp((now - actor.Actualizado).TotalSeconds, 0, .1);
            actor.Actualizado = now;
            var agent = agentes?.FirstOrDefault(a => a.Id == actor.AgenteId);
            var policy = actor.Politica = escena.PoliticaPara(actor.InstanciaId);
            var working = policy.PriorizarTrabajo && agent?.Estado == "EN_CURSO";
            if (agent is not null && (actor.UltimaEjecucion != agent.EjecucionId || actor.UltimoEstadoAgente != agent.Estado))
            {
                actor.UltimaEjecucion = agent.EjecucionId; actor.UltimoEstadoAgente = agent.Estado;
                if (!actor.ObjetoId.HasValue && actor.Ruta.Count == 0)
                {
                    var reaction = policy.Reacciones.FirstOrDefault(r => r.Evento == agent.Estado);
                    if (reaction is not null && escena.Recurso(escena.Instancias[actor.InstanciaId]).TryGetProperty("clips", out var clips) && clips.EnumerateArray().Any(c => c.GetString() == reaction.Animacion))
                    { actor.Clip = reaction.Animacion; actor.Bucle = false; actor.Estado = "REACCIONANDO"; actor.Detalle = agent.Estado == "COMPLETADA" ? "Resultado disponible" : "La tarea necesita atenciÃƒÂ³n"; actor.Hasta = now.AddSeconds(reaction.DuracionSegundos); }
                }
            }
            if (actor.Estado == "REACCIONANDO") { if (now < actor.Hasta) continue; actor.Estado = "EN_REPOSO"; actor.Clip = actor.Reposo; actor.Bucle = true; }
            // Keep a stable workplace even for characters created without an assignment.
            if (policy.AsignarPuestoAutomaticamente) actor.PuestoId ??= escena.Instancias
                .Where(p => p.Value.TryGetProperty("interactions", out var actions) && actions.EnumerateArray().Any(EsTrabajo)
                    && !actores.Any(other => other.Id != actor.Id && other.PuestoId == p.Key))
                .OrderBy(p => actor.Posicion.Distancia(Punto.Leer(p.Value.GetProperty("position"))))
                .Select(p => (Guid?)p.Key).FirstOrDefault();
            var workplace = actor.PuestoId;
            if (working && workplace.HasValue && actor.ObjetoId.HasValue && actor.ObjetoId != workplace && !actor.Saliendo) Cancelar(actor, now, "Agente ocupado; liberando actividad ambiental");
            if (actor.VolverInicio && !actor.ObjetoId.HasValue && actor.Origen is { } home)
            {
                actor.VolverInicio = false;
                actor.Ruta = nav.Ruta(actor.Posicion, home, actor, actores);
                if (actor.Ruta.Count > 0) { actor.Clip = actor.Caminar; actor.Bucle = true; actor.Estado = "CAMINANDO"; actor.Detalle = "Regresando a su lugar"; }
            }
            if (!actor.Saliendo && actor.EsperaObjeto is { } waitObject && actor.EsperaAccion is { } waitAction)
            {
                if (now >= actor.EsperaHasta) Cancelar(actor, now, "No hay un recorrido o lugar disponible");
                else if (!Intentar(escena, actores, actor, waitObject, waitAction, now)) continue;
            }
            if (actor.ObjetoId.HasValue && now >= actor.Limite) Cancelar(actor, now, "Actividad vencida; plaza liberada");
            if (actor.Ruta.Count > 0)
            {
                var budget = actor.Velocidad * delta;
                while (budget > 0 && actor.Ruta.Count > 0)
                {
                    var target = actor.Ruta[0]; var distance = actor.Posicion.Distancia(target);
                    if (distance < .01) { actor.Ruta.RemoveAt(0); continue; }
                    var move = Math.Min(Math.Min(budget, .08), distance);
                    var next = new Punto(actor.Posicion.X + (target.X - actor.Posicion.X) * move / distance, actor.Posicion.Y, actor.Posicion.Z + (target.Z - actor.Posicion.Z) * move / distance);
                    if (!nav.Libre(next, actor.Radio, actor.Id, actores, actor.Abierto ? actor.DestinoPasoId ?? actor.ObjetoId : null))
                    {
                        var goal = actor.Ruta[^1]; actor.Ruta = nav.Ruta(actor.Posicion, goal, actor, actores, actor.Abierto ? actor.DestinoPasoId ?? actor.ObjetoId : null);
                        if (actor.Ruta.Count == 0) Cancelar(actor, now, "Ruta bloqueada; actividad cancelada");
                        break;
                    }
                    actor.Orientacion = Math.Atan2(next.X - actor.Posicion.X, next.Z - actor.Posicion.Z) * 180 / Math.PI;
                    actor.Posicion = next; budget -= move;
                }
                actor.Estado = actor.Ruta.Count > 0 ? "CAMINANDO" : actor.ObjetoId.HasValue ? "INTERACTUANDO" : "EN_REPOSO"; actor.Clip = actor.Ruta.Count > 0 ? actor.Caminar : actor.Reposo;
            }
            var action = Accion(escena, actor);
            if (actor.Saliendo) {
                if (actor.Ruta.Count == 0) {
                    var pendingObject = actor.EsperaObjeto; var pendingAction = actor.EsperaAccion;
                    Cancelar(actor, now, "Puesto liberado");
                    actor.EsperaObjeto = pendingObject; actor.EsperaAccion = pendingAction;
                }
                continue;
            }
            if (action is { } a && actor.Ruta.Count == 0)
            {
                var steps = a.GetProperty("steps");
                if (actor.Paso < 0 || now >= actor.Hasta)
                {
                    actor.Paso++;
                    if (actor.Paso >= steps.GetArrayLength()) { Cancelar(actor, now, "Actividad completada"); continue; }
                    var step = steps[actor.Paso]; var kind = step.GetProperty("kind").GetString();
                    if (step.TryGetProperty("targetId", out var targetId)) {
                        var nextTarget = targetId.GetGuid();
                        if (!escena.Instancias.ContainsKey(nextTarget)) { Cancelar(actor, now, "El mueble de destino ya no existe"); continue; }
                        if (actor.DestinoPasoId != nextTarget) {
                            actor.DestinoPasoId = nextTarget;
                            if (kind == "MOVE_LOCAL") actor.Aproximacion = escena.Local(escena.Instancias[nextTarget], Punto.Leer(step.GetProperty("point")));
                        }
                    }
                    if (step.TryGetProperty("carryCup", out var carry)) actor.LlevaTaza = carry.GetBoolean();
                    actor.Bucle = step.TryGetProperty("loop", out var loop) && loop.GetBoolean();
                    actor.Oculto = step.TryGetProperty("hidden", out var hidden) && hidden.GetBoolean();
                    actor.DesplazamientoY = step.TryGetProperty("offsetY", out var offset) ? offset.GetDouble() : 0;
                    actor.Hasta = now.AddSeconds(step.GetProperty("duration").GetDouble()); actor.Estado = "INTERACTUANDO";
                    actor.Orientacion = escena.Instancias[(actor.DestinoPasoId ?? actor.ObjetoId)!.Value].GetProperty("rotation").GetDouble() + a.GetProperty("orientation").GetDouble();
                    actor.Clip = kind == "ACTOR_CLIP" ? step.GetProperty("clip").GetString()! : actor.Reposo;
                    if (kind == "OBJECT_CLIP") actor.ClipObjeto = step.GetProperty("clip").GetString()!;
                    if (kind == "SET_STATE") actor.Abierto = step.GetProperty("open").GetBoolean();
                    if (kind == "MOVE_LOCAL")
                    {
                        var goal = escena.Local(escena.Instancias[(actor.DestinoPasoId ?? actor.ObjetoId)!.Value], Punto.Leer(step.GetProperty("point")));
                        actor.Ruta = nav.Ruta(actor.Posicion, goal, actor, actores, actor.Abierto ? actor.DestinoPasoId ?? actor.ObjetoId : null);
                        if (actor.Ruta.Count == 0) { Cancelar(actor, now, "Paso no transitable"); continue; }
                        actor.Clip = actor.Caminar;
                        actor.Bucle = true;
                    }
                }
            }
            if (actor.ObjetoId.HasValue && actor.ClipObjeto.Length > 0) objects.Add(new(actor.ObjetoId.Value, actor.ClipObjeto, actor.Abierto));
            else if (actor.ObjetoId.HasValue && action is { } doorAction && doorAction.GetProperty("steps").EnumerateArray().Any(s => s.GetProperty("kind").GetString() == "SET_STATE"))
                objects.Add(new(actor.ObjetoId.Value, "", actor.Abierto));
            if (action is { } active && actor.Estado == "INTERACTUANDO" && active.TryGetProperty("deviceId", out var deviceId))
                objects.Add(new(deviceId.GetGuid(), "", true, active.GetProperty("deviceMode").GetString()));
            if (!actor.ObjetoId.HasValue && actor.Ruta.Count == 0 && (actor.Autonomo || actor.Regresar && workplace.HasValue) && now >= actor.Hasta)
            {
                var onlyWork = working || !actor.Autonomo && actor.Regresar;
                var candidates = escena.Instancias.Where(p => p.Value.TryGetProperty("interactions", out var actions) && actions.GetArrayLength() > 0 && (!onlyWork || p.Key == workplace))
                    .Select(p => (p.Key, p.Value, Actions: p.Value.GetProperty("interactions").EnumerateArray().Select(a => (Action: a, Order: OrdenActividad(a, policy))).Where(a => double.IsFinite(a.Order)).OrderBy(a => a.Order).ToArray()))
                    .Where(p => p.Actions.Length > 0).OrderBy(p => actor.Regresar && p.Key == workplace ? -1 : p.Actions[0].Order).ToArray();
                var found = false;
                foreach (var (id, item, actions) in candidates.Take(policy.MaximoCandidatos))
                {
                    foreach (var (candidate, _) in actions)
                        if ((!EsTrabajo(candidate) || id == workplace) && Intentar(escena, actores, actor, id, candidate.GetProperty("id").GetGuid(), now)) { found = true; break; }
                    if (found) break;
                }
                if (!found)
                {
                    if (working) { actor.Hasta = now.AddSeconds(policy.ReintentoTrabajoSegundos); actor.Estado = "EN_REPOSO"; actor.Clip = actor.Reposo; actor.Detalle = "Agente en ejecucion; puesto sin actividad disponible"; continue; }
                    for (var attempt = 0; policy.PermitirPaseos && attempt < policy.IntentosPaseo; attempt++)
                    {
                        var target = new Punto(actor.Posicion.X + Random.Shared.Next(-(int)(policy.AlcancePaseo / policy.PasoMuestreoPaseo), (int)(policy.AlcancePaseo / policy.PasoMuestreoPaseo) + 1) * policy.PasoMuestreoPaseo, actor.Posicion.Y, actor.Posicion.Z + Random.Shared.Next(-(int)(policy.AlcancePaseo / policy.PasoMuestreoPaseo), (int)(policy.AlcancePaseo / policy.PasoMuestreoPaseo) + 1) * policy.PasoMuestreoPaseo);
                        actor.Ruta = nav.Ruta(actor.Posicion, target, actor, actores);
                        if (actor.Ruta.Count > 0) { actor.Estado = "CAMINANDO"; actor.Clip = actor.Caminar; actor.Detalle = "Paseo ambiental"; break; }
                    }
                    actor.Hasta = now.AddSeconds(policy.EsperaPaseoSegundos);
                    if (actor.Ruta.Count == 0) { actor.Estado = "EN_REPOSO"; actor.Clip = actor.Reposo; actor.Detalle = "Sin actividad accesible"; }
                }
            }
        }
        return objects;
    }
}
