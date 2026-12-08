using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.LlamadasModelo.Domain.Entities;

public sealed class LlamadaModelo : IRegistro<Guid, LlamadaModeloDatos>
{
    internal void IdentificarOperacion(string? clave) => ClaveOperacion = clave;

    public string? ClaveOperacion { get; private set; }

    public string? IdentificadorProveedor { get; private set; }
    public long? TokensReservados { get; private set; }
    public decimal? CostoReservado { get; private set; }
    public string? EstadoReserva { get; private set; }

    internal void ConfigurarOrquestacion(string? identificadorProveedor, long? tokensReservados, decimal? costoReservado, string? estadoReserva)
    {
        IdentificadorProveedor = identificadorProveedor;
        TokensReservados = tokensReservados;
        CostoReservado = costoReservado;
        EstadoReserva = estadoReserva;
    }

    private LlamadaModelo()
    {
    }

    public Guid Id { get; private set; }

    public Guid OficinaId { get; private set; }

    public Guid EjecucionId { get; private set; }

    public Guid ModeloId { get; private set; }

    public Guid ProveedorId { get; private set; }

    public Guid ProveedorCredencialId { get; private set; }

    public Guid PoliticaEnrutamientoId { get; private set; }

    public string MotivoSeleccion { get; private set; } = string.Empty;

    public int NumeroIntento { get; private set; }

    public string Estado { get; private set; } = string.Empty;

    public string? ErrorCodigo { get; private set; }

    public long? TokensEntrada { get; private set; }

    public long? TokensSalida { get; private set; }

    public decimal? CostoEntradaAplicado { get; private set; }

    public decimal? CostoSalidaAplicado { get; private set; }

    public string? Moneda { get; private set; }

    public decimal? CostoTotal { get; private set; }

    public DateTimeOffset FechaHoraInicio { get; private set; }

    public DateTimeOffset? FechaHoraFin { get; private set; }

    public Guid Clave => Id;

    public bool Disponible => true;

    public bool BajaLogica => false;

    public static LlamadaModelo Crear(LlamadaModeloDatos datos, DateTimeOffset fecha)
    {
        var entidad = new LlamadaModelo
        {
            Id = Guid.NewGuid(),
            FechaHoraInicio = fecha.ToUniversalTime()
        };
        entidad.Aplicar(datos);
        return entidad;
    }

    public void Actualizar(LlamadaModeloDatos datos, DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
        Aplicar(datos);
    }

    public void DarDeBaja(DateTimeOffset fecha)
    {
        ReglasRegistro.Requerir(Disponible, "El registro está inactivo.");
    }

    private void Aplicar(LlamadaModeloDatos datos)
    {
        Validar(datos);
        ReglasRegistro.Cronologia(FechaHoraInicio, datos.FechaHoraFin, nameof(FechaHoraFin));
        OficinaId = datos.OficinaId;
        EjecucionId = datos.EjecucionId;
        ModeloId = datos.ModeloId;
        ProveedorId = datos.ProveedorId;
        ProveedorCredencialId = datos.ProveedorCredencialId;
        PoliticaEnrutamientoId = datos.PoliticaEnrutamientoId;
        MotivoSeleccion = datos.MotivoSeleccion.Trim();
        NumeroIntento = datos.NumeroIntento;
        Estado = datos.Estado.Trim();
        ErrorCodigo = datos.ErrorCodigo?.Trim();
        TokensEntrada = datos.TokensEntrada;
        TokensSalida = datos.TokensSalida;
        CostoEntradaAplicado = datos.CostoEntradaAplicado;
        CostoSalidaAplicado = datos.CostoSalidaAplicado;
        Moneda = datos.Moneda?.Trim();
        CostoTotal = datos.CostoTotal;
        FechaHoraFin = datos.FechaHoraFin?.ToUniversalTime();
    }

    private static void Validar(LlamadaModeloDatos datos)
    {
        ReglasRegistro.Identificador(datos.OficinaId, nameof(OficinaId));
        ReglasRegistro.Identificador(datos.EjecucionId, nameof(EjecucionId));
        ReglasRegistro.Identificador(datos.ModeloId, nameof(ModeloId));
        ReglasRegistro.Identificador(datos.ProveedorId, nameof(ProveedorId));
        ReglasRegistro.Identificador(datos.ProveedorCredencialId, nameof(ProveedorCredencialId));
        ReglasRegistro.Identificador(datos.PoliticaEnrutamientoId, nameof(PoliticaEnrutamientoId));
        ReglasRegistro.Texto(datos.MotivoSeleccion, nameof(MotivoSeleccion));
        ReglasRegistro.Requerir(datos.NumeroIntento >= 1, "NumeroIntento debe ser mayor o igual a 1.");
        ReglasRegistro.Texto(datos.Estado, nameof(Estado));
        ReglasRegistro.Requerir((datos.TokensEntrada is null || datos.TokensEntrada >= 0), "TokensEntrada debe ser mayor o igual a 0.");
        ReglasRegistro.Requerir((datos.TokensSalida is null || datos.TokensSalida >= 0), "TokensSalida debe ser mayor o igual a 0.");
        ReglasRegistro.Requerir((datos.CostoEntradaAplicado is null || datos.CostoEntradaAplicado >= 0), "CostoEntradaAplicado debe ser mayor o igual a 0.");
        ReglasRegistro.Requerir((datos.CostoSalidaAplicado is null || datos.CostoSalidaAplicado >= 0), "CostoSalidaAplicado debe ser mayor o igual a 0.");

        ReglasRegistro.Requerir(datos.Moneda is null || !string.IsNullOrWhiteSpace(datos.Moneda), "Moneda no puede estar vacia.");
        ReglasRegistro.Requerir((datos.CostoTotal is null || datos.CostoTotal >= 0), "CostoTotal debe ser mayor o igual a 0.");
    }
}
