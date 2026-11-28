using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentesPermisos.Domain.Entities;

public sealed class AgentePermiso : IRegistro<AgentePermisoClave, AgentePermisoDatos>
{
    private AgentePermiso()
    {
    }

    public Guid AgenteId { get; private set; }

    public Guid PermisoId { get; private set; }

    public bool Permitido { get; private set; }

    public DateTimeOffset FechaRegistro { get; private set; }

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
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
    }

    private void Aplicar(AgentePermisoDatos datos)
    {
        Validar(datos);

        AgenteId = datos.AgenteId;
        PermisoId = datos.PermisoId;
        Permitido = datos.Permitido;
    }

    private static void Validar(AgentePermisoDatos datos)
    {
        ReglasRegistro.Identificador(datos.AgenteId, nameof(AgenteId));
        ReglasRegistro.Identificador(datos.PermisoId, nameof(PermisoId));
    }
}
