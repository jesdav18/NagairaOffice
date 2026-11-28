using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentesModelos.Domain.Entities;

public sealed class AgenteModelo : IRegistro<AgenteModeloClave, AgenteModeloDatos>
{
    private AgenteModelo()
    {
    }

    public Guid AgenteId { get; private set; }

    public Guid ModeloId { get; private set; }

    public bool Activo { get; private set; }

    public bool Predeterminado { get; private set; }

    public int Prioridad { get; private set; }

    public DateTimeOffset FechaRegistro { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public AgenteModeloClave Clave => new(AgenteId, ModeloId);

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static AgenteModelo Crear(AgenteModeloDatos datos, DateTimeOffset fecha)
    {
        var entidad = new AgenteModelo
        {
            Activo = true,
            FechaRegistro = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(AgenteModeloDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Requerir(AgenteId == datos.AgenteId && ModeloId == datos.ModeloId, "La clave compuesta no se puede modificar.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaRegistro, fecha, nameof(FechaModificacion));
        Aplicar(datos);
        FechaModificacion = fecha.ToUniversalTime();
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaRegistro, fecha, nameof(FechaModificacion));
        Activo = false;
        FechaModificacion = fecha.ToUniversalTime();
    }

    private void Aplicar(AgenteModeloDatos datos)
    {
        Validar(datos);

        AgenteId = datos.AgenteId;
        ModeloId = datos.ModeloId;
        Predeterminado = datos.Predeterminado;
        Prioridad = datos.Prioridad;
    }

    private static void Validar(AgenteModeloDatos datos)
    {
        ReglasRegistro.Identificador(datos.AgenteId, nameof(AgenteId));
        ReglasRegistro.Identificador(datos.ModeloId, nameof(ModeloId));
        ReglasRegistro.Requerir(datos.Prioridad >= 0, "Prioridad debe ser mayor o igual a 0.");
    }
}
