
namespace Nagaira.Office.Features.LlamadasModelo.Domain.Entities;

public sealed record LlamadaModeloDatos(
    Guid OficinaId,
    Guid EjecucionId,
    Guid ModeloId,
    Guid ProveedorId,
    Guid ProveedorCredencialId,
    Guid PoliticaEnrutamientoId,
    string MotivoSeleccion,
    int NumeroIntento,
    string Estado,
    string? ErrorCodigo,
    long? TokensEntrada,
    long? TokensSalida,
    decimal? CostoEntradaAplicado,
    decimal? CostoSalidaAplicado,
    string? Moneda,
    decimal? CostoTotal,
    DateTimeOffset? FechaHoraFin);
