using Nagaira.Office.Features.Oficinas.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Domain;

public sealed class OficinaTests
{
    private readonly DateTimeOffset _fecha = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void CrearNormalizaContenidoEInicializaEstado()
    {
        var oficina = Oficina.Crear("  Desarrollo  ", "  Equipo  ", _fecha);

        Assert.NotEqual(Guid.Empty, oficina.Id);
        Assert.Equal("Desarrollo", oficina.Nombre);
        Assert.Equal("Equipo", oficina.Descripcion);
        Assert.True(oficina.Activo);
        Assert.Equal(_fecha, oficina.FechaCreacion);
        Assert.Null(oficina.FechaModificacion);
        Assert.Null(oficina.PoliticaEnrutamientoId);
        Assert.Null(oficina.AgenteOrquestadorId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\t\n")]
    public void CrearRechazaNombreVacio(string? nombre)
    {
        Assert.Throws<DomainValidationException>(() => Oficina.Crear(nombre!, null, _fecha));
    }

    [Fact]
    public void CrearConvierteFechaAUtc()
    {
        var oficina = Oficina.Crear("Oficina", null, _fecha.ToOffset(TimeSpan.FromHours(-6)));

        Assert.Equal(TimeSpan.Zero, oficina.FechaCreacion.Offset);
        Assert.Equal(_fecha, oficina.FechaCreacion);
    }

    [Fact]
    public void ActualizarConservaIdentidadYFechaDeCreacion()
    {
        var oficina = Oficina.Crear("Inicial", "Inicial", _fecha);
        var id = oficina.Id;

        oficina.Actualizar("  Nueva  ", null, _fecha.AddMinutes(1));

        Assert.Equal(id, oficina.Id);
        Assert.Equal(_fecha, oficina.FechaCreacion);
        Assert.Equal("Nueva", oficina.Nombre);
        Assert.Null(oficina.Descripcion);
        Assert.Equal(_fecha.AddMinutes(1), oficina.FechaModificacion);
    }

    [Fact]
    public void ActualizacionInvalidaNoMutaLaEntidad()
    {
        var oficina = Oficina.Crear("Inicial", "Descripción", _fecha);

        Assert.Throws<DomainValidationException>(() => oficina.Actualizar(" ", null, _fecha));
        Assert.Equal("Inicial", oficina.Nombre);
        Assert.Equal("Descripción", oficina.Descripcion);
        Assert.Null(oficina.FechaModificacion);
    }

    [Fact]
    public void RechazaFechasQueRetrocedenSinMutarEstado()
    {
        var oficina = Oficina.Crear("Inicial", null, _fecha);

        Assert.Throws<DomainValidationException>(() => oficina.Actualizar("Nueva", null, _fecha.AddMinutes(-1)));
        Assert.Throws<DomainValidationException>(() => oficina.Desactivar(_fecha.AddMinutes(-1)));
        Assert.Equal("Inicial", oficina.Nombre);
        Assert.True(oficina.Activo);
        Assert.Null(oficina.FechaModificacion);
    }

    [Fact]
    public void DesactivarConservaDatosEImpideMutacionesPosteriores()
    {
        var oficina = Oficina.Crear("Oficina", null, _fecha);

        oficina.Desactivar(_fecha.AddMinutes(1));

        Assert.False(oficina.Activo);
        Assert.Equal("Oficina", oficina.Nombre);
        Assert.Equal(_fecha.AddMinutes(1), oficina.FechaModificacion);
        Assert.Throws<DomainConflictException>(() => oficina.Actualizar("Nueva", null, _fecha.AddMinutes(2)));
        Assert.Throws<DomainConflictException>(() => oficina.Desactivar(_fecha.AddMinutes(2)));
    }
}
