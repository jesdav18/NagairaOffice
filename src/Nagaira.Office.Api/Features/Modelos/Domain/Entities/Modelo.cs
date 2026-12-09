using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Modelos.Domain.Entities;

public sealed class Modelo : IRegistro<Guid, ModeloDatos>
{
    private Modelo()
    {
    }

    public Guid Id { get; private set; }

    public Guid ProveedorId { get; private set; }

    public string Nombre { get; private set; } = string.Empty;

    public string? Descripcion { get; private set; }

    public string Identificador { get; private set; } = string.Empty;

    public bool Activo { get; private set; }

    public decimal? CostoEntrada { get; private set; }

    public decimal? CostoSalida { get; private set; }

    public long? VentanaContexto { get; private set; }

    public int? MaxTokensSalida { get; private set; }

    public decimal? CalidadEstimada { get; private set; }

    public DateTimeOffset? FechaUltimaSincronizacion { get; private set; }

    public string OrigenDatos { get; private set; } = string.Empty;

    public string? Moneda { get; private set; }

    public long? UnidadPrecioTokens { get; private set; }

    public string? ConfiguracionRuntime { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => Activo;

    public bool BajaLogica => true;

    public static Modelo Crear(ModeloDatos datos, DateTimeOffset fecha)
    {
        var entidad = new Modelo
        {
            Id = Guid.NewGuid(),
            Activo = true
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(ModeloDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        ReglasRegistro.Requerir(ProveedorId == datos.ProveedorId, "ProveedorId no se puede cambiar después de crear el registro.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Activo = false;
    }

    private void Aplicar(ModeloDatos datos)
    {
        Validar(datos);

        ProveedorId = datos.ProveedorId;
        Nombre = datos.Nombre.Trim();
        Descripcion = datos.Descripcion?.Trim();
        Identificador = datos.Identificador.Trim();
        CostoEntrada = datos.CostoEntrada;
        CostoSalida = datos.CostoSalida;
        VentanaContexto = datos.VentanaContexto;
        MaxTokensSalida = datos.MaxTokensSalida;
        CalidadEstimada = datos.CalidadEstimada;
        FechaUltimaSincronizacion = datos.FechaUltimaSincronizacion?.ToUniversalTime();
        OrigenDatos = datos.OrigenDatos.Trim();
        Moneda = datos.Moneda?.Trim().ToUpperInvariant();
        UnidadPrecioTokens = datos.UnidadPrecioTokens;
        ConfiguracionRuntime = ConfiguracionRuntimeModelo.Leer(datos.ConfiguracionRuntime)?.Serializar();
    }

    private static void Validar(ModeloDatos datos)
    {
        ReglasRegistro.Identificador(datos.ProveedorId, nameof(ProveedorId));
        ReglasRegistro.Texto(datos.Nombre, nameof(Nombre));
        ReglasRegistro.Texto(datos.Identificador, nameof(Identificador));
        ReglasRegistro.Requerir((datos.CostoEntrada is null || datos.CostoEntrada >= 0), "CostoEntrada debe ser mayor o igual a 0.");
        ReglasRegistro.Requerir((datos.CostoSalida is null || datos.CostoSalida >= 0), "CostoSalida debe ser mayor o igual a 0.");
        ReglasRegistro.Requerir((datos.VentanaContexto is null || datos.VentanaContexto >= 1), "VentanaContexto debe ser mayor o igual a 1.");
        ReglasRegistro.Requerir((datos.MaxTokensSalida is null || datos.MaxTokensSalida >= 1), "MaxTokensSalida debe ser mayor o igual a 1.");
        ReglasRegistro.Requerir((datos.CalidadEstimada is null || datos.CalidadEstimada >= 0), "CalidadEstimada debe ser mayor o igual a 0.");
        ReglasRegistro.Requerir(datos.UnidadPrecioTokens is null or > 0, "UnidadPrecioTokens debe ser positiva.");
        ReglasRegistro.Requerir(datos.Moneda is null || !string.IsNullOrWhiteSpace(datos.Moneda), "Moneda no puede estar vacia.");
        ReglasRegistro.Texto(datos.OrigenDatos, nameof(OrigenDatos));
    }
}
