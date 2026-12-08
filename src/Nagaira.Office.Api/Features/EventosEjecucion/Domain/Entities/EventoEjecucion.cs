using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.EventosEjecucion.Domain.Entities;

public sealed class EventoEjecucion : IRegistro<Guid, EventoEjecucionDatos>
{
    public Guid? InvocacionHerramientaId { get; private set; }
    public long? Secuencia { get; private set; }
    public string? Datos { get; private set; }

    private EventoEjecucion()
    {
    }

    public Guid Id { get; private set; }

    public Guid EjecucionId { get; private set; }

    public string Tipo { get; private set; } = string.Empty;

    public string Detalle { get; private set; } = string.Empty;

    public DateTimeOffset FechaEvento { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => true;

    public bool BajaLogica => false;

    public static EventoEjecucion Crear(EventoEjecucionDatos datos, DateTimeOffset fecha)
    {
        var entidad = new EventoEjecucion
        {
            Id = Guid.NewGuid(),
            FechaEvento = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(EventoEjecucionDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(InvocacionHerramientaId is null, "El historial de herramientas es inmutable.");
        ReglasRegistro.Requerir(Disponible, "El registro estÃ¡ inactivo.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(InvocacionHerramientaId is null, "El historial de herramientas es inmutable.");
        ReglasRegistro.Requerir(Disponible, "El registro estÃ¡ inactivo.");
    }

    private void Aplicar(EventoEjecucionDatos datos)
    {
        Validar(datos);

        EjecucionId = datos.EjecucionId;
        Tipo = datos.Tipo.Trim();
        Detalle = datos.Detalle.Trim();
    }

    private static void Validar(EventoEjecucionDatos datos)
    {
        ReglasRegistro.Identificador(datos.EjecucionId, nameof(EjecucionId));
        ReglasRegistro.Texto(datos.Tipo, nameof(Tipo));
        ReglasRegistro.Texto(datos.Detalle, nameof(Detalle));
    }

    internal void VincularHerramienta(Guid invocacion, long secuencia)
    {
        InvocacionHerramientaId = invocacion;
        Secuencia = secuencia;
    }

}
