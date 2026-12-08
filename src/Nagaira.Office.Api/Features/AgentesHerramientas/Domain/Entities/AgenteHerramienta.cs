using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;

public sealed class AgenteHerramienta : IRegistro<AgenteHerramientaClave, AgenteHerramientaDatos>
{
    private AgenteHerramienta()
    {
    }

    public Guid OficinaId { get; private set; }

    public Guid AgenteId { get; private set; }

    public Guid HerramientaId { get; private set; }

    public bool Activo { get; private set; }

    public DateTimeOffset FechaRegistro { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    internal void ConfigurarDisponibilidad(bool activo, DateTimeOffset fecha)
    {
        Activo = activo;
        FechaModificacion = fecha;
    }

    public AgenteHerramientaClave Clave => new(AgenteId, HerramientaId);

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static AgenteHerramienta Crear(AgenteHerramientaDatos datos, DateTimeOffset fecha)
    {
        var entidad = new AgenteHerramienta
        {
            Activo = true,
            FechaRegistro = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(AgenteHerramientaDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Requerir(AgenteId == datos.AgenteId && HerramientaId == datos.HerramientaId, "La clave compuesta no se puede modificar.");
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

    private void Aplicar(AgenteHerramientaDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        AgenteId = datos.AgenteId;
        HerramientaId = datos.HerramientaId;
    }

    private static void Validar(AgenteHerramientaDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.AgenteId, nameof(AgenteId));
        ReglasRegistro.Identificador(datos.HerramientaId, nameof(HerramientaId));
    }
}
