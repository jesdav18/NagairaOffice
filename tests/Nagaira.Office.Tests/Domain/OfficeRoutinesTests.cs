using System.Text.Json;
using System.Text.Json.Nodes;
using Nagaira.Office.Features.Ambiente.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Domain;

public sealed class OfficeRoutinesTests
{
    [Fact]
    public void ManualOrderReplacesAnActiveActivity()
    {
        var scene = Scene(); var motor = new MotorAmbiental(); var actors = motor.Crear(scene, Now);
        motor.Ordenar(scene, actors, new(actors[0].InstanciaId, Chair, Action), Now);
        motor.Ordenar(scene, actors, new(actors[0].InstanciaId, Chair, Action), Now.AddSeconds(.1));
        Assert.Equal(Chair, actors[0].ObjetoId);
        Assert.Equal(Action, actors[0].AccionId);
    }
    [Fact]
    public void DisabledProfileActivitiesAreNotChosenAutonomously()
    {
        var original = Scene();
        var root = JsonNode.Parse(JsonSerializer.Serialize(new { document=original.Documento, resources=original.Recursos.Values, policy=AmbientTestConfiguration.Policy, environment=new ConfiguracionAmbiente(30,15,45) }))!;
        root["policy"]!["Actividades"]![0]!["Habilitada"] = false;
        root["policy"]!["PermitirPaseos"] = false;
        root["document"]!["instances"]![0]!["actor"]!["autonomous"] = true;
        var scene = new EscenaAmbiental(root.ToJsonString()); var motor = new MotorAmbiental(); var actors=motor.Crear(scene,Now);
        motor.Avanzar(scene,actors,Now.AddSeconds(4));
        Assert.Null(actors[0].ObjetoId); Assert.Empty(actors[0].Ruta);
        Assert.Throws<DomainConflictException>(() => motor.Ordenar(scene,actors,new(actors[0].InstanciaId,Chair,Action),Now.AddSeconds(4)));
    }
    [Fact]
    public void DatabasePrioritySelectsTheConfiguredRoutine()
    {
        var original=Scene();var second=Guid.NewGuid();
        var root=JsonNode.Parse(JsonSerializer.Serialize(new {document=original.Documento,resources=original.Recursos.Values,policy=AmbientTestConfiguration.Policy,environment=new ConfiguracionAmbiente(30,15,45)}))!;
        root["policy"]!["EstrategiaSeleccion"]="PRIORIDAD";
        root["policy"]!["Actividades"]![0]!["Prioridad"]=10;
        root["policy"]!["Actividades"]!.AsArray().Add(JsonSerializer.SerializeToNode(new ActividadPerfil(second,0,1,true)));
        root["document"]!["instances"]![0]!["actor"]!["autonomous"]=true;
        var actions=root["document"]!["instances"]!.AsArray().Last()!["interactions"]!.AsArray();
        var added=actions[0]!.DeepClone();added["id"]=second;added["routineId"]=second;actions.Add(added);
        var scene=new EscenaAmbiental(root.ToJsonString());var motor=new MotorAmbiental();var actors=motor.Crear(scene,Now);
        motor.Avanzar(scene,actors,Now.AddSeconds(.1));
        Assert.Equal(second,actors[0].AccionId);
    }
    [Fact]
    public void DelayedResponsePreservesWalkingAndShortActionsForPlayback()
    {
        var scene = Scene(); var motor = new MotorAmbiental(); var actors = motor.Crear(scene, Now);
        motor.Ordenar(scene, actors, new(actors[0].InstanciaId, Chair, Action), Now);
        var sequence = new List<PasoAmbiental>();
        motor.Avanzar(scene, actors, Now.AddSeconds(4), secuencia: sequence);
        Assert.Equal(40, sequence.Count);
        Assert.Contains(sequence, s => s.Actores[0].Clip == "walk");
        Assert.Contains(sequence, s => s.Actores[0].Abierto && s.Actores[0].Paso == 0);
        Assert.Equal("work", sequence[^1].Actores[0].Clip);
        Assert.True(sequence[0].Actores[0].Posicion.Distancia(sequence[^1].Actores[0].Posicion) > 1);
        Assert.All(sequence, s => Assert.Empty(s.Actores[0].Ruta));
    }
    [Fact]
    public void SlowRequestsDoNotLoseWalkingTime()
    {
        var scene = Scene(); var motor = new MotorAmbiental(); var actors = motor.Crear(scene, Now);
        actors[0].Ruta = [new Punto(0, 0, 5)];
        motor.Avanzar(scene, actors, Now.AddSeconds(4));
        Assert.InRange(actors[0].Posicion.Z, 3.99, 4.01);
        Assert.Equal("walk", actors[0].Clip);
    }
    [Fact]
    public void DelayedSnapshotIncludesIntermediateInteractionSteps()
    {
        var scene = Scene(); var motor = new MotorAmbiental();
        var frequent = motor.Crear(scene, Now); var delayed = motor.Crear(scene, Now);
        motor.Ordenar(scene, frequent, new(frequent[0].InstanciaId, Chair, Action), Now);
        motor.Ordenar(scene, delayed, new(delayed[0].InstanciaId, Chair, Action), Now);
        for (var n = 1; n <= 40; n++) motor.Avanzar(scene, frequent, Now.AddMilliseconds(n * 100));
        motor.Avanzar(scene, delayed, Now.AddSeconds(4));
        Assert.Equal("work", delayed[0].Clip);
        Assert.Equal(frequent[0].Paso, delayed[0].Paso);
        Assert.Equal(frequent[0].Hasta, delayed[0].Hasta);
        Assert.True(frequent[0].Posicion.Distancia(delayed[0].Posicion) < .001);
    }
    [Fact]
    public void NewCommandDoesNotUseElapsedTimeBeforeTheCommand()
    {
        var scene = Scene(); var motor = new MotorAmbiental(); var actors = motor.Crear(scene, Now);
        motor.Ordenar(scene, actors, new(actors[0].InstanciaId, Chair, Action), Now.AddSeconds(4));
        motor.Avanzar(scene, actors, Now.AddSeconds(4));
        Assert.Equal(new Punto(0, 0, 0), actors[0].Posicion);
        Assert.Equal(-1, actors[0].Paso);
    }
    private static readonly Guid Chair = Guid.Parse("aaaaaaaa-aaaa-4aaa-8aaa-aaaaaaaaaaaa");
    private static readonly Guid Action = Guid.Parse("bbbbbbbb-bbbb-4bbb-8bbb-bbbbbbbbbbbb");
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-11-27T00:00:00Z");
    private static EscenaAmbiental Scene(bool second = false, bool missingClip = false)
    {
        var actors = new List<object> {
            new {id=Guid.NewGuid(),name="Uno",resource="person-a",position=new[]{0,0,0},rotation=0,scale=1,actor=new {agentId=(Guid?)null,workplaceId=(Guid?)null,idleClip="idle",walkClip="walk",radius=.2,speed=1,autonomous=false}}
        };
        if(second) actors.Add(new {id=Guid.NewGuid(),name="Dos",resource="person-b",position=new[]{-1,0,0},rotation=0,scale=1,actor=new {agentId=(Guid?)null,workplaceId=(Guid?)null,idleClip="idle",walkClip="walk",radius=.2,speed=1,autonomous=false}});
        actors.Add(new {id=Chair,name="Silla",resource="chair",position=new[]{2,0,0},rotation=0,scale=1,interactions=new[]{new {id=Action,routineId=AmbientTestConfiguration.Routine,activityType="TRABAJO",name="Trabajar",point=new[]{-.8,0,0},orientation=0,actorResource="",group="puesto",conditions=new[]{"SLOT_FREE","REACHABLE"},steps=new object[]{
            new {kind="SET_STATE",clip="",duration=.1,open=true},
            new {kind="MOVE_LOCAL",clip="",duration=.1,point=new[]{0,0,0}},
            new {kind="ACTOR_CLIP",clip="work",duration=3,loop=true,offsetY=.1},
            new {kind="MOVE_LOCAL",clip="",duration=.1,point=new[]{-.8,0,0}},
            new {kind="SET_STATE",clip="",duration=.1,open=false}
        }}}});
        var data=new { document=new {instances=actors,surfaces=new[]{new {id=Guid.NewGuid(),name="Piso",kind="floor",position=new[]{0,-.1,0},size=new[]{12,.2,12}}}}, resources=new object[]{
            new {id="person-a",type="PERSONAJE",pivot=new[]{0,0,0},clips=missingClip?new[]{"idle","walk"}:new[]{"idle","walk","work"}},
            new {id="person-b",type="PERSONAJE",pivot=new[]{0,0,0},clips=new[]{"idle","walk","work"}},
            new {id="chair",type="OBJETO",pivot=new[]{0,0,0},bounds=new {min=new[]{-.3,0,-.3},max=new[]{.3,1,.3}},clips=Array.Empty<string>()}
        }};
        return AmbientTestConfiguration.Scene(JsonSerializer.Serialize(data));
    }
    [Fact]
    public void MultiStationRoutineReservesDestinationAndCarriesCupAcrossMovement()
    {
        var original=Scene(second:true);var root=JsonNode.Parse(JsonSerializer.Serialize(new {document=original.Documento,resources=original.Recursos.Values}))!;
        var items=root["document"]!["instances"]!.AsArray();var station=items.Last()!;var seat=station.DeepClone();var seatId=Guid.NewGuid();
        seat["id"]=seatId;seat["position"]=JsonSerializer.SerializeToNode(new[]{2,0,3});items.Add(seat);
        station["interactions"]![0]!["steps"]=JsonSerializer.SerializeToNode(new object[]{
            new {kind="WAIT",clip="",duration=.1,carryCup=true},
            new {kind="MOVE_LOCAL",clip="",duration=.1,point=new[]{-.8,0,0},targetId=seatId},
            new {kind="ACTOR_CLIP",clip="work",duration=3,loop=true,targetId=seatId},
            new {kind="WAIT",clip="",duration=.1,carryCup=false}});
        var scene=AmbientTestConfiguration.Scene(root.ToJsonString());var motor=new MotorAmbiental();var actors=motor.Crear(scene,Now);
        motor.Ordenar(scene,actors,new(actors[0].InstanciaId,Chair,Action),Now);
        motor.Ordenar(scene,actors,new(actors[1].InstanciaId,seatId,Action),Now);
        Assert.Equal("ESPERANDO",actors[1].Estado);
        var drank=false;var carried=false;
        for(var n=1;n<200;n++) {
            motor.Avanzar(scene,actors,Now.AddSeconds(n*.1));
            carried|=actors[0].LlevaTaza&&actors[0].Estado=="CAMINANDO";
            if(actors[0].LlevaTaza&&actors[0].Clip=="work") {
                drank=true;Assert.Equal(seatId,actors[0].DestinoPasoId);
                var restored=JsonSerializer.Deserialize<ActorAmbiental>(JsonSerializer.Serialize(actors[0]))!;
                Assert.True(restored.LlevaTaza);Assert.Equal(seatId,restored.DestinoPasoId);
            }
        }
        Assert.True(carried);Assert.True(drank);Assert.False(actors[0].LlevaTaza);
    }
    [Fact]
    public void AutonomousWorkKeepsOneChairAcrossActivities()
    {
        var original=Scene();
        var root=JsonNode.Parse(JsonSerializer.Serialize(new {document=original.Documento,resources=original.Recursos.Values}))!;
        var items=root["document"]!["instances"]!.AsArray();
        items[0]!["actor"]!["autonomous"]=true;
        var other=items.Last()!.DeepClone();
        var otherId=Guid.NewGuid();other["id"]=otherId;other["position"]=JsonSerializer.SerializeToNode(new[]{2,0,3});items.Add(other);
        var scene=AmbientTestConfiguration.Scene(root.ToJsonString());var motor=new MotorAmbiental();var actors=motor.Crear(scene,Now);
        var visits=0;
        for(var n=1;n<2400;n++) {
            motor.Avanzar(scene,actors,Now.AddSeconds(n*.1));
            Assert.Equal(Chair,actors[0].PuestoId);
            if(actors[0].ObjetoId.HasValue) {Assert.Equal(Chair,actors[0].ObjetoId);visits++;}
        }
        Assert.True(visits>100);
    }
    [Fact]
    public void SharedRoutineAcceptsDifferentCharacterResourcesAndWaitsForSeat()
    {
        var scene=Scene(second:true);var motor=new MotorAmbiental();var actors=motor.Crear(scene,Now);
        motor.Ordenar(scene,actors,new(actors[0].InstanciaId,Chair,Action),Now);
        motor.Ordenar(scene,actors,new(actors[1].InstanciaId,Chair,Action),Now);
        Assert.Equal("ESPERANDO",actors[1].Estado);
        var served=new HashSet<Guid>();
        for(var n=1;n<250;n++) {
            motor.Avanzar(scene,actors,Now.AddSeconds(n*.1));
            Assert.True(actors.Count(a=>a.ObjetoId==Chair)<=1);
            foreach(var actor in actors.Where(a=>a.Clip=="work")) {served.Add(actor.Id);Assert.True(actor.Bucle);Assert.Equal(.1,actor.DesplazamientoY);}
        }
        Assert.Equal(2,served.Count);
    }
    [Fact]
    public void MissingAnimationIsRejectedBeforeReserving()
    {
        var scene=Scene(missingClip:true);var motor=new MotorAmbiental();var actors=motor.Crear(scene,Now);
        Assert.Throws<DomainConflictException>(()=>motor.Ordenar(scene,actors,new(actors[0].InstanciaId,Chair,Action),Now));
        Assert.Null(actors[0].ObjetoId);Assert.Null(actors[0].EsperaObjeto);
    }
    [Fact]
    public void CancelWhileSeatedExitsBeforeReleasingReservation()
    {
        var scene=Scene();var motor=new MotorAmbiental();var actors=motor.Crear(scene,Now);var actor=actors[0];
        motor.Ordenar(scene,actors,new(actor.InstanciaId,Chair,Action),Now);
        var n=0;
        while(actor.Clip!="work"&&n<100)motor.Avanzar(scene,actors,Now.AddSeconds(++n*.1));
        Assert.Equal("work",actor.Clip);
        motor.Ordenar(scene,actors,new(actor.InstanciaId,null,null,true),Now.AddSeconds(n*.1));
        Assert.True(actor.Saliendo);Assert.Equal(Chair,actor.ObjetoId);
        for(var k=1;k<30;k++)motor.Avanzar(scene,actors,Now.AddSeconds((n+k)*.1));
        Assert.Null(actor.ObjetoId);Assert.False(actor.Oculto);Assert.Equal(0,actor.DesplazamientoY);
        Assert.True(new NavegacionAmbiental(scene).Libre(actor.Posicion,actor.Radio,actor.Id,actors));
    }
    [Fact]
    public void TelevisionCannotBeReservedByTwoDifferentSeats()
    {
        var original=Scene(second:true);var root=JsonNode.Parse(JsonSerializer.Serialize(new {document=original.Documento,resources=original.Recursos.Values}))!;
        var items=root["document"]!["instances"]!.AsArray();var chair=items.Last()!;var action=chair["interactions"]![0]!;
        action["deviceId"]=Chair;action["deviceMode"]="tv";
        var other=chair.DeepClone();var otherId=Guid.NewGuid();other["id"]=otherId;other["position"]=JsonSerializer.SerializeToNode(new[]{2,0,3});other["interactions"]![0]!["deviceMode"]="play";items.Add(other);
        var scene=AmbientTestConfiguration.Scene(root.ToJsonString());var motor=new MotorAmbiental();var actors=motor.Crear(scene,Now);
        motor.Ordenar(scene,actors,new(actors[0].InstanciaId,Chair,Action),Now);
        motor.Ordenar(scene,actors,new(actors[1].InstanciaId,otherId,Action),Now);
        Assert.Equal("ESPERANDO",actors[1].Estado);Assert.Null(actors[1].ObjetoId);
    }
    [Fact]
    public void ActorStateSurvivesPersistenceWhileWaiting()
    {
        var scene=Scene(second:true);var motor=new MotorAmbiental();var actors=motor.Crear(scene,Now);
        motor.Ordenar(scene,actors,new(actors[0].InstanciaId,Chair,Action),Now);
        motor.Ordenar(scene,actors,new(actors[1].InstanciaId,Chair,Action),Now);
        var restored=JsonSerializer.Deserialize<List<ActorAmbiental>>(JsonSerializer.Serialize(actors))!;
        Assert.Equal(Chair,restored[1].EsperaObjeto);Assert.Equal(Action,restored[1].EsperaAccion);
        Assert.Equal(actors[0].Aproximacion,restored[0].Aproximacion);
        Assert.Equal(actors[0].Origen,restored[0].Origen);
    }
}
