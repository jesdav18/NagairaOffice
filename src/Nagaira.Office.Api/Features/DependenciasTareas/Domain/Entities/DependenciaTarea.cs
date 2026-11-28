using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.DependenciasTareas.Domain.Entities;

public sealed class DependenciaTarea : IRegistro<DependenciaTareaClave, DependenciaTareaDatos>
{
    private DependenciaTarea()
    {
    }

    public Guid OficinaId { get; private set; }

    public Guid TareaId { get; private set; }

    public Guid TareaPredecesoraId { get; private set; }

    public string TipoDependencia { get; private set; } = string.Empty;

    public Guid SolicitudId { get; private set; }

    public DependenciaTareaClave Clave => new(TareaId, TareaPredecesoraId);

    public bool Disponible => true;

    public bool BajaLogica => false;

    public static DependenciaTarea Crear(DependenciaTareaDatos datos, DateTimeOffset fecha)
    {
        var entidad = new DependenciaTarea();
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(DependenciaTareaDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Requerir(TareaId == datos.TareaId && TareaPredecesoraId == datos.TareaPredecesoraId, "La clave compuesta no se puede modificar.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
    }

    private void Aplicar(DependenciaTareaDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        TareaId = datos.TareaId;
        TareaPredecesoraId = datos.TareaPredecesoraId;
        TipoDependencia = datos.TipoDependencia.Trim();
        SolicitudId = datos.SolicitudId;
    }

    private static void Validar(DependenciaTareaDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.TareaId, nameof(TareaId));
        ReglasRegistro.Identificador(datos.TareaPredecesoraId, nameof(TareaPredecesoraId));
        ReglasRegistro.Texto(datos.TipoDependencia, nameof(TipoDependencia));
        ReglasRegistro.Identificador(datos.SolicitudId, nameof(SolicitudId));
        ReglasRegistro.Requerir(datos.TareaId != datos.TareaPredecesoraId, "Una tarea no puede depender de sí misma.");
    }
}
