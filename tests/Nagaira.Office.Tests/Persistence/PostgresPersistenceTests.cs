using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Oficinas.Infrastructure.Persistence;
using Nagaira.Office.Infrastructure.Persistence;
using Npgsql;

namespace Nagaira.Office.Tests.Persistence;

public sealed class PostgresPersistenceTests
{
    [PostgresFact]
    public async Task RepositorioPersisteActualizaYDesactivaDentroDeTransaccionRevertida()
    {
        await using var context = CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var repository = new OficinaRepository(context);
        var oficina = Oficina.Crear("Prueba PostgreSQL", "Persistencia", DateTimeOffset.UtcNow);

        await repository.AgregarAsync(oficina, CancellationToken.None);
        await repository.GuardarCambiosAsync(CancellationToken.None);
        context.ChangeTracker.Clear();
        var persisted = await repository.ObtenerActivaAsync(oficina.Id, CancellationToken.None);

        Assert.NotNull(persisted);
        Assert.Equal(oficina.Nombre, persisted.Nombre);
        Assert.Equal(TimeSpan.Zero, persisted.FechaCreacion.Offset);
        Assert.Null(persisted.AgenteOrquestadorId);
        persisted.Actualizar("Actualizada", null, DateTimeOffset.UtcNow);
        await repository.GuardarCambiosAsync(CancellationToken.None);
        context.ChangeTracker.Clear();
        var updated = await repository.ObtenerActivaAsync(oficina.Id, CancellationToken.None);
        Assert.Equal("Actualizada", updated!.Nombre);
        Assert.NotNull(updated.FechaModificacion);
        updated.Desactivar(DateTimeOffset.UtcNow);
        await repository.GuardarCambiosAsync(CancellationToken.None);
        context.ChangeTracker.Clear();

        Assert.Null(await repository.ObtenerActivaAsync(oficina.Id, CancellationToken.None));
        Assert.DoesNotContain(await repository.ListarActivasAsync(CancellationToken.None), item => item.Id == oficina.Id);
        Assert.False((await context.Oficinas.IgnoreQueryFilters().SingleAsync(item => item.Id == oficina.Id)).Activo);
        await repository.ComprobarPersistenciaAsync(CancellationToken.None);
        await transaction.RollbackAsync();
    }

    [PostgresFact]
    public async Task ActualizacionObsoletaProduceConflictoDeConcurrencia()
    {
        await using var context = CreateContext();
        await using var transaction = await context.Database.BeginTransactionAsync();
        var oficina = Oficina.Crear("Concurrencia", null, DateTimeOffset.UtcNow);
        context.Oficinas.Add(oficina);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        var firstCopy = await context.Oficinas.SingleAsync(item => item.Id == oficina.Id);
        context.Entry(firstCopy).State = EntityState.Detached;
        var staleCopy = await context.Oficinas.SingleAsync(item => item.Id == oficina.Id);
        context.Entry(staleCopy).State = EntityState.Detached;
        context.Attach(firstCopy);
        firstCopy.Desactivar(DateTimeOffset.UtcNow);
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        context.Attach(staleCopy);
        staleCopy.Actualizar("Cambio obsoleto", null, DateTimeOffset.UtcNow);

        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => context.SaveChangesAsync());

        await transaction.RollbackAsync();
    }

    private static OfficeDbContext CreateContext()
    {
        var connection = Environment.GetEnvironmentVariable("NAGAIRA_TEST_POSTGRES");
        var settings = new NpgsqlConnectionStringBuilder(connection);

        if (settings.Database is null || !settings.Database.EndsWith("_tests", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("La base de integración debe terminar en _tests.");
        }

        var options = new DbContextOptionsBuilder<OfficeDbContext>().UseNpgsql(settings.ConnectionString).Options;
        return new OfficeDbContext(options);
    }
}
