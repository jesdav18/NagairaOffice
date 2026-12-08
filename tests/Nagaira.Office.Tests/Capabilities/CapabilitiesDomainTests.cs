using Nagaira.Office.Features.AccionesHerramientas.Domain;
using Nagaira.Office.Features.ConexionesHerramientas.Domain;
using Nagaira.Office.Features.RecursosTrabajo.Domain;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Tests.Capabilities;

public sealed class CapabilitiesDomainTests
{
    [Theory]
    [InlineData("LECTURA")]
    [InlineData("ESCRITURA")]
    [InlineData("LECTURA_ESCRITURA")]
    public void RepresentaAccesoSimultaneo(string modo)
    {
        InvocacionHerramientaRecurso.ValidarModo(modo);
    }

    [Fact]
    public void RechazaModoDesconocido()
    {
        Assert.Throws<DomainValidationException>(() => InvocacionHerramientaRecurso.ValidarModo("ADMIN"));
    }

    [Theory]
    [InlineData("documentos")]
    [InlineData("catalogo_publicitario")]
    [InlineData("repositorio")]
    public void EspacioCompartidoEsGenerico(string tipo)
    {
        var datos = new RecursoTrabajoDatos("espacio", "Compartido", null, tipo, "workspace:equipo", "{}", null, Guid.NewGuid(), "COMPARTIDO", null);
        var recurso = RecursoTrabajo.Crear(Guid.NewGuid(), Guid.NewGuid(), datos, DateTimeOffset.UtcNow);
        Assert.Equal(tipo, recurso.Tipo);
        Assert.Null(recurso.AgentePropietarioId);
        Assert.Equal("SIN_APROVISIONAR", recurso.EstadoDisponibilidad);
        Assert.Throws<DomainValidationException>(() => RecursoTrabajo.Crear(Guid.NewGuid(), Guid.NewGuid(), datos with { ModoComparticion = "INDIVIDUAL" }, DateTimeOffset.UtcNow));
        Assert.Throws<DomainValidationException>(() => RecursoTrabajo.Crear(Guid.NewGuid(), Guid.NewGuid(), datos with { EntornoEjecucionId = null }, DateTimeOffset.UtcNow));
    }

    [Theory]
    [InlineData("PERMITIDO")]
    [InlineData("REQUIERE_APROBACION")]
    [InlineData("PROHIBIDO")]
    public void PermisoTieneUnSoloNivel(string nivel)
    {
        var regla = AgentePermiso.Crear(new(Guid.NewGuid(), Guid.NewGuid(), nivel, Guid.NewGuid()), DateTimeOffset.UtcNow);
        Assert.Equal(nivel, regla.NivelAutorizacion);
        Assert.Throws<DomainValidationException>(() => regla.ConfigurarAlcance(regla.OficinaId, Guid.Empty, null, null, null, "{}", null, null, true, regla.Version));
    }

    [Theory]
    [InlineData("{\"headers\":{\"Authorization\":\"Bearer secret\"}}")]
    [InlineData("{\"password\":\"secret\"}")]
    [InlineData("{\"url\":\"https://user:secret@example.com\"}")]
    public void NoAdmiteSecretosEnConfiguracion(string json)
    {
        Assert.Throws<DomainValidationException>(() => ReglasConfiguracion.JsonSeguro(json, "config"));
    }

    [Fact]
    public void EdicionObsoletaNoSobrescribe()
    {
        var datos = new ConexionHerramientaDatos("api", "API", null, "REST", "{}", null);
        var conexion = ConexionHerramienta.Crear(Guid.NewGuid(), Guid.NewGuid(), datos, DateTimeOffset.UtcNow);
        conexion.Actualizar(datos with { Nombre = "Nuevo" }, 1, true, DateTimeOffset.UtcNow);
        Assert.Throws<DomainConflictException>(() => conexion.Actualizar(datos, 1, true, DateTimeOffset.UtcNow));
        Assert.Equal("Nuevo", conexion.Nombre);
    }

    [Fact]
    public void RolesDeRecursosExigenTipoYModoInclusoLecturaEscritura()
    {
        ReglasConfiguracion.RolesRecursos("{\"destino\":{\"tipos\":[\"documentos\"],\"modoAcceso\":\"LECTURA_ESCRITURA\"}}", true);
        Assert.Throws<DomainValidationException>(() => ReglasConfiguracion.RolesRecursos("{}", true));
        Assert.Throws<DomainValidationException>(() => ReglasConfiguracion.RolesRecursos("{\"destino\":{}}", true));
    }

    [Fact]
    public void ContratoDeAccionEsInmutablePeroRevocable()
    {
        var datos = new AccionHerramientaDatos(Guid.NewGuid(), "leer", 1, "Leer", "Leer recurso", "{}", "{}", "{}", "{}", false, false, Guid.NewGuid(), "LECTURA", "CONTROL_LOCAL", 20, 1024);
        var accion = AccionHerramienta.Crear(Guid.NewGuid(), Guid.NewGuid(), datos, DateTimeOffset.UtcNow);
        Assert.Throws<DomainConflictException>(() => accion.Actualizar(datos with { TimeoutSegundos = 40 }, 1, true, DateTimeOffset.UtcNow));
        accion.Actualizar(datos, 1, false, DateTimeOffset.UtcNow);
        Assert.False(accion.Activo);
        Assert.Equal(1, accion.Version);
        Assert.Equal(2, accion.Revision);
    }
}
