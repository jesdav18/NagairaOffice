using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

public sealed class AgentePermiso : IRegistro<AgentePermisoClave, AgentePermisoDatos>
{
    private AgentePermiso()
    {
    }

    public Guid Id { get; private set; } = Guid.NewGuid();
    public Guid OficinaId { get; private set; }
    public Guid? HerramientaId { get; private set; }
    public Guid? AccionHerramientaId { get; private set; }
    public Guid? RecursoId { get; private set; }
    public Guid? EntornoId { get; private set; }
    public string Restricciones { get; private set; } = "{}";
    public DateTimeOffset? VigenteDesde { get; private set; }
    public DateTimeOffset? VigenteHasta { get; private set; }
    public long Version { get; private set; } = 1;
    public bool Activo { get; private set; } = true;

    public void ConfigurarAlcance(Guid oficina, Guid? herramienta, Guid? accion, Guid? recurso,
        Guid? entorno, string restricciones, DateTimeOffset? desde, DateTimeOffset? hasta, bool activo, long version)
    {
        ReglasRegistro.Identificador(oficina, nameof(oficina));
        ReglasRegistro.Identificador(herramienta, nameof(herramienta));
        ReglasRegistro.Identificador(accion, nameof(accion));
        ReglasRegistro.Identificador(recurso, nameof(recurso));
        ReglasRegistro.Identificador(entorno, nameof(entorno));
        ReglasRegistro.Requerir(Version == version, "El permiso cambio. Actualiza antes de guardar.");
        ReglasRegistro.Requerir(OficinaId == Guid.Empty || OficinaId == oficina, "No se puede cambiar la oficina.");
        ReglasRegistro.Requerir(accion is null || herramienta.HasValue, "Una accion requiere herramienta.");
        ReglasRegistro.Requerir(hasta is null || desde is null || hasta > desde, "Vigencia invalida.");
        ReglasConfiguracion.JsonSeguro(restricciones, nameof(restricciones));
        OficinaId = oficina;
        HerramientaId = herramienta;
        AccionHerramientaId = accion;
        RecursoId = recurso;
        EntornoId = entorno;
        Restricciones = restricciones;
        VigenteDesde = desde;
        VigenteHasta = hasta;
        Activo = activo;
        Version++;
    }

    internal void AsignarOficina(Guid oficina)
    {
        ReglasRegistro.Requerir(OficinaId == Guid.Empty || OficinaId == oficina, "Oficina invalida.");
        OficinaId = oficina;
    }

    public Guid AgenteId { get; private set; }

    public Guid PermisoId { get; private set; }

    public string NivelAutorizacion { get; private set; } = "PROHIBIDO";

    public DateTimeOffset FechaRegistro { get; private set; }

    internal void Identificar(Guid id)
    {
        ReglasRegistro.Requerir(id != Guid.Empty, "Identificador obligatorio.");
        Id = id;
    }

    public AgentePermisoClave Clave => new(AgenteId, PermisoId);

    public bool Disponible => true;

    public bool BajaLogica => false;

    public static AgentePermiso Crear(AgentePermisoDatos datos, DateTimeOffset fecha)
    {
        var entidad = new AgentePermiso
        {
            FechaRegistro = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(AgentePermisoDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Requerir(AgenteId == datos.AgenteId && PermisoId == datos.PermisoId, "La clave compuesta no se puede modificar.");
        Aplicar(datos);
        Version++;
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
    }

    private void Aplicar(AgentePermisoDatos datos)
    {
        Validar(datos);

        if (datos.OficinaId != Guid.Empty)
        {
            AsignarOficina(datos.OficinaId);
        }
        AgenteId = datos.AgenteId;
        PermisoId = datos.PermisoId;
        NivelAutorizacion = datos.NivelAutorizacion;
    }

    private static void Validar(AgentePermisoDatos datos)
    {
        ReglasRegistro.Requerir(datos.NivelAutorizacion is "PERMITIDO" or "REQUIERE_APROBACION" or "PROHIBIDO", "Nivel de autorizacion invalido.");
        ReglasRegistro.Identificador(datos.AgenteId, nameof(AgenteId));
        ReglasRegistro.Identificador(datos.PermisoId, nameof(PermisoId));
    }
}
