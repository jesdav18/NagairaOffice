using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Presupuestos.Domain;

public sealed record DatosPresupuesto(string Nombre, Guid? AgenteId, Guid? SolicitudId,
    decimal Limite, string Moneda, DateTimeOffset Desde, DateTimeOffset Hasta, bool Activo);

public sealed class PoliticaPresupuesto
{
    private PoliticaPresupuesto()
    {
    }

    public Guid Id { get; private set; }
    public Guid ClavePolitica { get; private set; }
    public Guid OficinaId { get; private set; }
    public Guid? AgenteId { get; private set; }
    public Guid? SolicitudId { get; private set; }
    public string Nombre { get; private set; } = string.Empty;
    public decimal Limite { get; private set; }
    public string Moneda { get; private set; } = string.Empty;
    public DateTimeOffset Desde { get; private set; }
    public DateTimeOffset Hasta { get; private set; }
    public long Revision { get; private set; }
    public bool Activo { get; private set; }
    public bool Vigente { get; private set; }
    public DateTimeOffset FechaCreacion { get; private set; }

    public static PoliticaPresupuesto Crear(Guid oficina, Guid clave, long revision,
        DatosPresupuesto datos, DateTimeOffset ahora)
    {
        ReglasRegistro.Identificador(oficina, nameof(OficinaId));
        ReglasRegistro.Identificador(clave, nameof(ClavePolitica));
        ReglasRegistro.Identificador(datos.AgenteId, nameof(AgenteId));
        ReglasRegistro.Identificador(datos.SolicitudId, nameof(SolicitudId));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Moneda, nameof(Moneda));
        ReglasRegistro.Requerir(datos.AgenteId is null || datos.SolicitudId is null,
            "Cada politica corresponde a una oficina, un agente o una solicitud.");
        ReglasRegistro.Requerir(datos.Limite >= 0 && revision > 0, "Limite o revision invalidos.");
        ReglasRegistro.Requerir(datos.Desde < datos.Hasta, "El periodo debe tener inicio y fin.");
        return new PoliticaPresupuesto
        {
            Id = Guid.NewGuid(),
            ClavePolitica = clave,
            OficinaId = oficina,
            AgenteId = datos.AgenteId,
            SolicitudId = datos.SolicitudId,
            Nombre = datos.Nombre.Trim(),
            Limite = datos.Limite,
            Moneda = datos.Moneda.Trim().ToUpperInvariant(),
            Desde = datos.Desde.ToUniversalTime(),
            Hasta = datos.Hasta.ToUniversalTime(),
            Revision = revision,
            Activo = datos.Activo,
            Vigente = true,
            FechaCreacion = ahora.ToUniversalTime()
        };
    }

    public void Sustituir()
    {
        ReglasRegistro.Requerir(Vigente, "La politica ya fue sustituida.");
        Vigente = false;
    }
}
