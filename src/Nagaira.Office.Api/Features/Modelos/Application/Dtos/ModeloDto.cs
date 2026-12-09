
namespace Nagaira.Office.Features.Modelos.Application.Dtos;

public sealed record ModeloDto(
    Guid Id,
    Guid ProveedorId,
    string Nombre,
    string? Descripcion,
    string Identificador,
    bool Activo,
    decimal? CostoEntrada,
    decimal? CostoSalida,
    long? VentanaContexto,
    int? MaxTokensSalida,
    decimal? CalidadEstimada,
    DateTimeOffset? FechaUltimaSincronizacion,
    string OrigenDatos,
    string? Moneda = null,
    long? UnidadPrecioTokens = null,
    Nagaira.Office.Features.Modelos.Domain.ConfiguracionRuntimeModelo? ConfiguracionRuntime = null);
