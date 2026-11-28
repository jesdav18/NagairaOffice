using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Moq;
using Nagaira.Office.Features.Oficinas.Application.Dtos;
using Npgsql;

namespace Nagaira.Office.Tests.Integration;

public sealed class OficinaApiTests
{
    [Fact]
    public async Task CicloCompletoDeOficinaRespetaBajaLogica()
    {
        await using var factory = new OfficeApiFactory();
        using var client = factory.CreateClient();
        var path = factory.OfficePath;

        var created = await client.PostAsJsonAsync(path, new GuardarOficinaDto("Inicial", "Equipo"));

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var oficina = await created.Content.ReadFromJsonAsync<OficinaDto>();
        Assert.NotNull(oficina);
        Assert.EndsWith($"{path}/{oficina.Id}", created.Headers.Location!.ToString());
        Assert.Equal(oficina, await client.GetFromJsonAsync<OficinaDto>(created.Headers.Location));
        Assert.Single((await client.GetFromJsonAsync<OficinaDto[]>(path))!);

        var updated = await client.PutAsJsonAsync($"{path}/{oficina.Id}", new GuardarOficinaDto("Nueva", null));

        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var actualizada = await updated.Content.ReadFromJsonAsync<OficinaDto>();
        Assert.Equal("Nueva", actualizada!.Nombre);
        Assert.Equal(oficina.FechaCreacion, actualizada.FechaCreacion);
        Assert.NotNull(actualizada.FechaModificacion);

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync($"{path}/{oficina.Id}")).StatusCode);
        Assert.Empty((await client.GetFromJsonAsync<OficinaDto[]>(path))!);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"{path}/{oficina.Id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.DeleteAsync($"{path}/{oficina.Id}")).StatusCode);
        var inactiveUpdate = await client.PutAsJsonAsync($"{path}/{oficina.Id}", new GuardarOficinaDto("Otra", null));
        Assert.Equal(HttpStatusCode.NotFound, inactiveUpdate.StatusCode);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("{\"nombre\":\" \"}")]
    [InlineData("{\"nombre\":null}")]
    [InlineData("{\"nombre\":\"Oficina\",\"activo\":false}")]
    [InlineData("{\"nombre\":\"Oficina\",\"campoDesconocido\":null}")]
    [InlineData("{")]
    public async Task SolicitudesInvalidasRetornanProblemDetails(string json)
    {
        await using var factory = new OfficeApiFactory();
        using var client = factory.CreateClient();
        using var content = new StringContent(json, Encoding.UTF8, "application/json");

        var response = await client.PostAsync(factory.OfficePath, content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal(400, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Status);
        factory.Repository.Verify(repository => repository.GuardarCambiosAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OficinaInexistenteRetornaProblemDetails404()
    {
        await using var factory = new OfficeApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync($"{factory.OfficePath}/{Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal(404, problem!.Status);
        Assert.True(problem.Extensions.ContainsKey("traceId"));
    }

    [Fact]
    public async Task ErrorInesperadoSeRegistraSinExponerDetallesInternos()
    {
        await using var factory = new OfficeApiFactory();
        factory.Repository.Setup(repository => repository.ListarActivasAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Detalle interno de prueba"));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(factory.OfficePath);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.DoesNotContain("Detalle interno de prueba", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task FalloDePostgresRetorna503()
    {
        await using var factory = new OfficeApiFactory();
        factory.Repository.Setup(repository => repository.ListarActivasAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NpgsqlException("Conexión fallida"));
        using var client = factory.CreateClient();

        var response = await client.GetAsync(factory.OfficePath);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
    }

    [Fact]
    public async Task ConflictoDeConcurrenciaRetorna409()
    {
        await using var factory = new OfficeApiFactory();
        factory.Repository.Setup(repository => repository.GuardarCambiosAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new DbUpdateConcurrencyException("La fila cambió"));
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(factory.OfficePath, new GuardarOficinaDto("Oficina", null));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(409, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Status);
    }

    [Fact]
    public async Task HealthDistingueProcesoVivoDePersistenciaDisponible()
    {
        await using var factory = new OfficeApiFactory();
        using var client = factory.CreateClient();
        var live = factory.TestConfiguration["Endpoints:Liveness"];
        var ready = factory.TestConfiguration["Endpoints:Readiness"];
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(live)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(ready)).StatusCode);
        factory.Repository.Setup(repository => repository.ComprobarPersistenciaAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new NpgsqlException("Base de datos no disponible"));

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(live)).StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync(ready)).StatusCode);
    }
}
