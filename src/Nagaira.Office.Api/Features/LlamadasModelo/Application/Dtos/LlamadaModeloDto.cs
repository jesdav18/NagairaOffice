
namespace Nagaira.Office.Features.LlamadasModelo.Application.Dtos;

public sealed record LlamadaModeloDto(
    Guid Id,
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
    DateTimeOffset FechaHoraInicio,
    DateTimeOffset? FechaHoraFin);
