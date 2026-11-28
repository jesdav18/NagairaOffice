using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.OficinasApariencias.Domain.Entities;

public sealed class OficinaApariencia : IRegistro<Guid, OficinaAparienciaDatos>
{
    private OficinaApariencia()
    {
    }

    public Guid Id { get; private set; }

    public Guid OficinaId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string Configuracion { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public DateTimeOffset FechaCreacion { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static OficinaApariencia Crear(OficinaAparienciaDatos datos, DateTimeOffset fecha)
    {
        var entidad = new OficinaApariencia
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaCreacion = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(OficinaAparienciaDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        Aplicar(datos);
        FechaModificacion = fecha.ToUniversalTime();
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Cronologia(FechaModificacion ?? FechaCreacion, fecha, nameof(FechaModificacion));
        Activo = false;
        FechaModificacion = fecha.ToUniversalTime();
    }

    private void Aplicar(OficinaAparienciaDatos datos)
    {
        Validar(datos);

        OficinaId = datos.OficinaId;
        Nombre = datos.Nombre.Trim();
        Configuracion = datos.Configuracion.Trim();
    }

    private static void Validar(OficinaAparienciaDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Configuracion, nameof(Configuracion));
        ReglasRegistro.Json(datos.Configuracion, nameof(Configuracion));
    }
}
