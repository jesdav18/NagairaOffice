using Microsoft.EntityFrameworkCore;
using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Infrastructure.Persistence;
using Nagaira.Office.Tests.Integration;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;

namespace Nagaira.Office.Tests.Persistence;

public sealed class PersistenceModelTests
{
    [Fact]
    public void RouterPermiteMetadatosYConsumoDesconocidosSinConexion()
    {
        using var factory = new OfficeApiFactory();
        var options = new DbContextOptionsBuilder<OfficeDbContext>()
            .UseNpgsql(factory.TestConfiguration["ConnectionStrings:Office"]).Options;
        using var context = new OfficeDbContext(options);
        var modelo = context.Model.FindEntityType(typeof(Modelo))!;
        var llamada = context.Model.FindEntityType(typeof(LlamadaModelo))!;
        Assert.True(modelo.FindProperty(nameof(Modelo.CostoEntrada))!.IsNullable);
        Assert.True(modelo.FindProperty(nameof(Modelo.CalidadEstimada))!.IsNullable);
        Assert.True(modelo.FindProperty(nameof(Modelo.UnidadPrecioTokens))!.IsNullable);
        Assert.True(llamada.FindProperty(nameof(LlamadaModelo.TokensEntrada))!.IsNullable);
        Assert.True(llamada.FindProperty(nameof(LlamadaModelo.CostoTotal))!.IsNullable);
        Assert.True(llamada.FindProperty(nameof(LlamadaModelo.Moneda))!.IsNullable);
        Assert.Contains(modelo.GetIndexes(), index => index.IsUnique
            && index.Properties.Select(property => property.Name).SequenceEqual(["ProveedorId", "Identificador"]));
    }

    [Fact]
    public void ModeloPostgresIncluyePoliticaOrquestacionSinMigracionesAutomaticas()
    {
        using var factory = new OfficeApiFactory();
        var options = new DbContextOptionsBuilder<OfficeDbContext>()
            .UseNpgsql(factory.TestConfiguration["ConnectionStrings:Office"])
            .Options;
        using var context = new OfficeDbContext(options);
        var entity = context.Model.FindEntityType(typeof(Oficina))!;

        Assert.Equal("Oficinas", entity.GetTableName());
        Assert.Equal(9, entity.GetProperties().Count());
        Assert.Equal("uuid", entity.FindProperty(nameof(Oficina.Id))!.GetColumnType());
        Assert.Equal("timestamp with time zone", entity.FindProperty(nameof(Oficina.FechaCreacion))!.GetColumnType());
        Assert.True(entity.FindProperty(nameof(Oficina.FechaModificacion))!.IsConcurrencyToken);
        Assert.True(entity.FindProperty(nameof(Oficina.Activo))!.IsConcurrencyToken);
        Assert.Contains("WHERE", context.Oficinas.ToQueryString());
        Assert.Contains("\"Activo\"", context.Oficinas.ToQueryString());
        Assert.Empty(context.Database.GetMigrations());
    }
}
