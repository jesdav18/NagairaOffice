using Microsoft.Extensions.Options;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Router.Domain;
using Nagaira.Office.Features.Router.Infrastructure.Security;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Router;

public sealed class SecretosYCatalogoTests
{
    [Fact]
    public void CredencialNoAceptaUnaClaveComoReferenciaPersistente()
    {
        var datos = new ProveedorCredencialDatos(Guid.NewGuid(), Guid.NewGuid(), "Principal", "clave-simulada");
        Assert.Throws<DomainValidationException>(() => ProveedorCredencial.Crear(datos, DateTimeOffset.UtcNow));
        var credencial = ProveedorCredencial.Crear(datos with { SecretoReferencia = "env:PRINCIPAL" }, DateTimeOffset.UtcNow);
        Assert.Equal("env:PRINCIPAL", credencial.SecretoReferencia);
    }

    [Fact]
    public async Task ResuelveReferenciaAisladaSinMostrarSecreto()
    {
        var escenario = new EscenarioRouter();
        var credencial = escenario.Modelo().Credencial;
        var nombre = escenario.Opciones.PrefijoSecretos + escenario.Oficina.ToString("N") + "_PRUEBA";
        Environment.SetEnvironmentVariable(nombre, "valor-simulado");
        try
        {
            var almacen = new AlmacenSecretosEntorno(Options.Create(escenario.Opciones));
            var secreto = await almacen.ResolverAsync(credencial, escenario.Oficina, CancellationToken.None);
            Assert.Equal("valor-simulado", secreto.Leer());
            Assert.DoesNotContain("valor-simulado", secreto.ToString());
            await Assert.ThrowsAsync<FalloProveedor>(() => almacen.ResolverAsync(credencial, Guid.NewGuid(), CancellationToken.None));
            await Assert.ThrowsAsync<FalloProveedor>(() => almacen.ResolverAsync(credencial with { Referencia = "env:PATH/../PRUEBA" }, escenario.Oficina, CancellationToken.None));
            await Assert.ThrowsAsync<FalloProveedor>(() => almacen.ResolverAsync(credencial with { Referencia = "clave-en-texto" }, escenario.Oficina, CancellationToken.None));
        }
        finally
        {
            Environment.SetEnvironmentVariable(nombre, null);
        }
    }

    [Fact]
    public void SincronizacionConservaCalidadYTarifasPersonalizadas()
    {
        var escenario = new EscenarioRouter();
        var fecha = DateTimeOffset.UtcNow;
        var modelo = Modelo.Crear(new ModeloDatos(escenario.Proveedor, "Anterior", null, "modelo",
            2, 3, 1000, 100, 9, null, "MANUAL", "USD", 1000), fecha);
        var descubierto = new ModeloDescubierto("modelo", "Actualizado", null, 2000, null, null);
        var conexion = new ConexionProveedor("SIMULADO", "https://example.invalid/", escenario.Modelo().Credencial);
        var datos = SincronizacionModelos.Combinar(conexion, descubierto, modelo, fecha);
        Assert.Equal(9, datos.CalidadEstimada);
        Assert.Equal(2, datos.CostoEntrada);
        Assert.Equal(3, datos.CostoSalida);
        Assert.Equal(100, datos.MaxTokensSalida);
        Assert.Equal(2000, datos.VentanaContexto);
        Assert.Equal(fecha, datos.FechaUltimaSincronizacion);
        var nuevo = SincronizacionModelos.Combinar(conexion, descubierto, null, fecha);
        Assert.Null(nuevo.CalidadEstimada);
        Assert.Null(nuevo.CostoEntrada);
        Assert.Null(nuevo.MaxTokensSalida);
        Assert.Null(Modelo.Crear(nuevo, fecha).CostoSalida);
    }
}
