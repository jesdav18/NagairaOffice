using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Solicitudes.Domain.Entities;

public sealed class Solicitud : IRegistro<Guid, SolicitudDatos>
{
    private Solicitud()
    {
    }

    public Guid Id { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid? AgenteOrquestadorId { get; private set; }

    public string Titulo { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public bool Activo { get; private set; }

    public string Estado { get; private set; } = string.Empty;

    public DateTimeOffset FechaRegistro { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Solicitud Crear(SolicitudDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Solicitud
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaRegistro = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(SolicitudDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaRegistro, fecha, nameof(FechaModificacion));
        ReglasRegistro.Requerir(OficinaId == datos.OficinaId, "OficinaId no se puede cambiar después de crear el registro.");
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

    private void Aplicar(SolicitudDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        AgenteOrquestadorId = datos.AgenteOrquestadorId;
        Titulo = datos.Titulo.Trim();
        Descripcion = datos.Descripcion?.Trim();
        Estado = datos.Estado.Trim();
    }

    private static void Validar(SolicitudDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.AgenteOrquestadorId, nameof(AgenteOrquestadorId));
        ReglasRegistro.Texto(datos.Titulo, nameof(Titulo));
        ReglasRegistro.Texto(datos.Estado, nameof(Estado));
    }
}
