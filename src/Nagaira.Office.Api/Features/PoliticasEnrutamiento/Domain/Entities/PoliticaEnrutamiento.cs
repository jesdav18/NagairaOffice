using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;

public sealed class PoliticaEnrutamiento : IRegistro<Guid, PoliticaEnrutamientoDatos>
{
    private PoliticaEnrutamiento()
    {
    }

    public Guid Id { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public string Estrategia { get; private set; } = string.Empty;

    public bool PermitirFallback { get; private set; }

    public int IntentosMaximos { get; private set; }

    public bool Activo { get; private set; }

    public DateTimeOffset FechaCreacion { get; private set; }

    public DateTimeOffset? FechaModificacion { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static PoliticaEnrutamiento Crear(PoliticaEnrutamientoDatos datos, DateTimeOffset fecha)
    {
        var entidad = new PoliticaEnrutamiento
        {
            Id = Guid.NewGuid(),
            Activo = true,
            FechaCreacion = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(PoliticaEnrutamientoDatos datos, DateTimeOffset fecha)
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

    private void Aplicar(PoliticaEnrutamientoDatos datos)
    {
        Validar(datos);

        Nombre = datos.Nombre.Trim();
        Descripcion = datos.Descripcion?.Trim();
        Estrategia = datos.Estrategia.Trim();
        PermitirFallback = datos.PermitirFallback;
        IntentosMaximos = datos.IntentosMaximos;
    }

    private static void Validar(PoliticaEnrutamientoDatos datos)
    {
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Estrategia, nameof(Estrategia));
        ReglasRegistro.Requerir(datos.IntentosMaximos >= 1, "IntentosMaximos debe ser mayor o igual a 1.");
    }
}
