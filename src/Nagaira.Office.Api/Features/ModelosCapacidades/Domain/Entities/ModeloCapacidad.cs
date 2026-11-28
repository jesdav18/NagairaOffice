using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;

public sealed class ModeloCapacidad : IRegistro<ModeloCapacidadClave, ModeloCapacidadDatos>
{
    private ModeloCapacidad()
    {
    }

    public Guid ModeloId { get; private set; }

    public Guid CapacidadId { get; private set; }

    public string OrigenDato { get; private set; } = string.Empty;

    public DateTimeOffset FechaVerificacion { get; private set; }

    public ModeloCapacidadClave Clave => new(ModeloId, CapacidadId);

    public bool Disponible => true;

    public bool BajaLogica => false;

    public static ModeloCapacidad Crear(ModeloCapacidadDatos datos, DateTimeOffset fecha)
    {
        var entidad = new ModeloCapacidad();
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(ModeloCapacidadDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Requerir(ModeloId == datos.ModeloId && CapacidadId == datos.CapacidadId, "La clave compuesta no se puede modificar.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
    }

    private void Aplicar(ModeloCapacidadDatos datos)
    {
        Validar(datos);

        ModeloId = datos.ModeloId;
        CapacidadId = datos.CapacidadId;
        OrigenDato = datos.OrigenDato.Trim();
        FechaVerificacion = datos.FechaVerificacion.ToUniversalTime();
    }

    private static void Validar(ModeloCapacidadDatos datos)
    {
        ReglasRegistro.Identificador(datos.ModeloId, nameof(ModeloId));
        ReglasRegistro.Identificador(datos.CapacidadId, nameof(CapacidadId));
        ReglasRegistro.Texto(datos.OrigenDato, nameof(OrigenDato));
    }
}
