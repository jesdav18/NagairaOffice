using System.Text.Json;
using Nagaira.Office.Features.Apariencias.Domain;

namespace Nagaira.Office.Tests.Domain;

public sealed class PuestosPersonajesTests
{
    [Fact]
    public void StoredWorkplaceWinsOverNearestAndSurvivesSerialization()
    {
        var actor=Guid.NewGuid();var near=Guid.NewGuid();var saved=Guid.NewGuid();
        var scene=JsonSerializer.SerializeToElement(new {instances=new object[]{
            new {id=actor,position=new[]{0,0,0},actor=new {workplaceId=(Guid?)null}},
            Chair(near,1),Chair(saved,4)}});
        var resolved=PuestosPersonajes.Resolver(scene,new Dictionary<Guid,Guid>{{actor,saved}});
        Assert.Equal(saved,resolved.GetProperty("instances")[0].GetProperty("actor").GetProperty("workplaceId").GetGuid());
        var reopened=PuestosPersonajes.Resolver(JsonSerializer.Deserialize<JsonElement>(resolved.GetRawText()),new Dictionary<Guid,Guid>());
        Assert.Equal(resolved.GetRawText(),reopened.GetRawText());
        Assert.Equal(JsonValueKind.Null,scene.GetProperty("instances")[0].GetProperty("actor").GetProperty("workplaceId").ValueKind);
    }
    [Fact]
    public void RemovedWorkplaceIsReplacedAndExplicitChoiceIsPreserved()
    {
        var one=Guid.NewGuid();var two=Guid.NewGuid();var chair=Guid.NewGuid();var other=Guid.NewGuid();
        var scene=JsonSerializer.SerializeToElement(new {instances=new object[]{
            new {id=one,position=new[]{0,0,0},actor=new {workplaceId=(Guid?)null}},
            new {id=two,position=new[]{0,0,0},actor=new {workplaceId=(Guid?)chair}},Chair(chair,1),Chair(other,4)}});
        var resolved=PuestosPersonajes.Resolver(scene,new Dictionary<Guid,Guid>{{one,Guid.NewGuid()}});
        Assert.Equal(other,resolved.GetProperty("instances")[0].GetProperty("actor").GetProperty("workplaceId").GetGuid());
        Assert.Equal(chair,resolved.GetProperty("instances")[1].GetProperty("actor").GetProperty("workplaceId").GetGuid());
    }
    private static object Chair(Guid id,int x)=>new {id,position=new[]{x,0,0},interactions=new[]{new {steps=new[]{new {kind="ACTOR_CLIP",clip="work"}}}}};
}
