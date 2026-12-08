using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Memorias.Domain.Entities;

public sealed class Memoria : IRegistro<Guid, MemoriaDatos>
{
    public Guid? UsuarioId { get; private set; }
    public Guid? MensajeOrigenId { get; private set; }
    public Guid? ArtefactoOrigenId { get; private set; }
    public string? Metadatos { get; private set; }

    private Memoria()
    {
    }

    public Guid Id { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid? AgenteId { get; private set; }

    public Guid? SolicitudId { get; private set; }

    public string Contenido { get; private set; } = string.Empty;

    public string Tipo { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaRegistro { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Memoria Crear(MemoriaDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Memoria
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaRegistro = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(MemoriaDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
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

    private void Aplicar(MemoriaDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        AgenteId = datos.AgenteId;
        SolicitudId = datos.SolicitudId;
        Contenido = datos.Contenido.Trim();
        Tipo = datos.Tipo.Trim();
    }

    private static void Validar(MemoriaDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.AgenteId, nameof(AgenteId));
        ReglasRegistro.Identificador(datos.SolicitudId, nameof(SolicitudId));
        ReglasRegistro.Texto(datos.Contenido, nameof(Contenido));
        ReglasRegistro.Texto(datos.Tipo, nameof(Tipo));
    }
}
