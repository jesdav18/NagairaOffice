using System.Text.Json;
using Moq;
using Nagaira.Office.Features.Orquestacion.Application;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.CatalogoGrafico.Application;
namespace Nagaira.Office.Tests.Router;

public sealed class OrquestacionTests
{
    [Theory]
    [InlineData("delegar")]
    [InlineData("comunicar")]
    [InlineData("incorporar")]
    public void AccionesRequierenDestinatario(string accion) => Assert.Throws<DomainValidationException>(() => ReglasDecision.Leer(JsonSerializer.Serialize(new DecisionAgente(accion, Texto: "contenido", Criterios: "criterios"))));
    [Fact] public void ComunicacionNoRequiereTarea() { var d = ReglasDecision.Leer(JsonSerializer.Serialize(new DecisionAgente("comunicar", Guid.NewGuid(), Texto: "Consulta"), new JsonSerializerOptions(JsonSerializerDefaults.Web))); Assert.Null(d.TareaId); }
    [Theory]
    [InlineData("{}")]
    [InlineData("no json")]
    [InlineData("{\"accion\":\"borrar_tabla\",\"texto\":\"x\"}")]
    public void RechazaDecisionesInvalidas(string json) => Assert.Throws<DomainValidationException>(() => ReglasDecision.Leer(json));
    [Fact] public void PoliticaNoAceptaPresupuestoImplicito() => Assert.Throws<DomainValidationException>(() => new PoliticaOrquestacion { Codigo = "x", Nombre = "x" }.Validar());
    [Fact]
    public async Task AccesoDenegadoNoInvocaPersistencia()
    {
        var access = new Mock<IAccesoCatalogo>(); access.Setup(x => x.ExigirAsync(It.IsAny<Guid?>(), true, It.IsAny<CancellationToken>())).ThrowsAsync(new AccesoDenegadoException("No"));
        var repo = new Mock<IOrquestacionRepository>(); var app = new OrquestacionAppService(repo.Object, access.Object);
        await Assert.ThrowsAsync<AccesoDenegadoException>(() => app.Crear(Guid.NewGuid(), Guid.NewGuid(), new(Guid.NewGuid(), "x"), default)); repo.VerifyNoOtherCalls();
    }
    [Fact]
    public async Task EndpointExigeSesionYPermisosSoloAdmin()
    {
        await using var factory = new Nagaira.Office.Tests.Integration.OfficeApiFactory(); using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Anonymous", "1"); Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await client.GetAsync("/api/orquestacion/" + Guid.NewGuid())).StatusCode);
        client.DefaultRequestHeaders.Remove("X-Test-Anonymous"); client.DefaultRequestHeaders.Add("X-Test-Role", "LECTOR");
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await client.PutAsync("/api/orquestacion/" + Guid.NewGuid() + "/permisos/" + Guid.NewGuid(), new StringContent("[]", System.Text.Encoding.UTF8, "application/json"))).StatusCode);
    }

}
