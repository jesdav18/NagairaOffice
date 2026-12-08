using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain;
using Nagaira.Office.Features.Orquestacion.Infrastructure;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Router;

public sealed class ReservaContextoTests
{
    [Fact]
    public void IncluyeInstruccionesHistorialUnicodeYSalidaSinDuplicarTexto()
    {
        var escenario = new EscenarioRouter();
        var solicitud = escenario.Solicitud with
        {
            Texto = new string('x', 1000000),
            Instrucciones = "Reglas",
            Mensajes = [new("user", "\u00e1\U0001F642"), new("assistant", "OK")],
            MaxTokensSalida = 2048
        };
        Assert.Equal(2446, SeleccionModelo.PresupuestoConservador(solicitud));
        Assert.Equal(2346, SeleccionModelo.PresupuestoConservador(solicitud with { MaxTokensSalida = 1948 }));
    }

    [OrchestrationPostgresFact]
    public async Task ReservaContextoRealEnModeloGrandeYConservaLimitesEIdempotencia()
    {
        await using var scope = await OrquestacionPostgresTests.Scope.Create();
        await scope.Repo.Crear(scope.Office, scope.User, new(Guid.NewGuid(), "Revisá Naga"), default);
        var billing = await OrquestacionPostgresTests.Billing(scope);
        var model = billing.Model with { VentanaContexto = 1050000, PrecioEntrada = .1m, PrecioSalida = .5m, UnidadPrecioTokens = 1000000 };
        var execution = await scope.Db.Set<Ejecucion>().AsNoTracking().SingleAsync();
        var lease = Guid.NewGuid();
        await scope.Db.Database.ExecuteSqlInterpolatedAsync($"""UPDATE "Ejecuciones" SET "Estado"='EN_CURSO',"TokenArrendamiento"={lease},"ArrendamientoHasta"={DateTimeOffset.UtcNow.AddMinutes(5)} WHERE "Id"={execution.Id}""");
        var request = new SolicitudRouter(scope.Office, execution.Id, "Revisá Naga", 1024, ["TEXTO"], [model.Credencial.Id], TokenProcesamiento: lease);
        LlamadaModelo Call(int attempt) => LlamadaModelo.Crear(new(scope.Office, execution.Id, model.Id, model.ProveedorId, model.Credencial.Id, billing.Policy, "TEST", attempt, "EN_CURSO", null, null, null, .0000001m, .0000005m, "USD", null, null), DateTimeOffset.UtcNow);
        var budget = new PresupuestoOrquestacion(scope.Db);
        var missingContext = await Assert.ThrowsAsync<DomainValidationException>(() => budget.Iniciar(Call(1), request, model with { VentanaContexto = null }, default));
        Assert.Contains("Ventana de contexto", missingContext.Message);
        Assert.Contains(model.Identificador, missingContext.Message);
        var missingPrice = await Assert.ThrowsAsync<DomainValidationException>(() => budget.Iniciar(Call(1), request, model with { PrecioEntrada = null }, default));
        Assert.Contains("Costo de entrada", missingPrice.Message);
        var missingUnit = await Assert.ThrowsAsync<DomainValidationException>(() => budget.Iniciar(Call(1), request, model with { UnidadPrecioTokens = null }, default));
        Assert.Contains("Tokens por unidad", missingUnit.Message);
        var wrongCurrency = await Assert.ThrowsAsync<DomainValidationException>(() => budget.Iniciar(Call(1), request, model with { Moneda = "EUR" }, default));
        Assert.Contains("EUR", wrongCurrency.Message);
        Assert.Empty(await scope.Db.Set<LlamadaModelo>().ToArrayAsync());
        var call = Call(1);
        await budget.Iniciar(call, request, model, default);
        scope.Db.ChangeTracker.Clear();
        var saved = await scope.Db.Set<LlamadaModelo>().AsNoTracking().SingleAsync();
        Assert.Equal(1356L, saved.TokensReservados);
        Assert.Equal(.0005452m, saved.CostoReservado);
        await Assert.ThrowsAsync<DomainValidationException>(() => budget.Iniciar(Call(1), request, model, default));
        var policy = await scope.Db.Set<PoliticaOrquestacion>().SingleAsync();
        policy.MaxTokensTotalesPorSolicitud = 2000;
        await scope.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DomainValidationException>(() => budget.Iniciar(Call(2), request, model, default));
        policy.MaxTokensTotalesPorSolicitud = 1000000;
        policy.PresupuestoMaximoPorSolicitud = .0006m;
        await scope.Db.SaveChangesAsync();
        await Assert.ThrowsAsync<DomainValidationException>(() => budget.Iniciar(Call(2), request, model, default));
        Assert.Equal(1, await scope.Db.Set<LlamadaModelo>().CountAsync());
        PresupuestoOrquestacion.Liquidar(call, new(100, 50, .000035m));
        Assert.Equal("LIQUIDADA", call.EstadoReserva);
        PresupuestoOrquestacion.Liquidar(call, new(null, null, null));
        Assert.Equal("INCIERTA", call.EstadoReserva);
        PresupuestoOrquestacion.Liquidar(call, new(2000, 50, .01m));
        Assert.Equal("INCIERTA", call.EstadoReserva);
    }
}
