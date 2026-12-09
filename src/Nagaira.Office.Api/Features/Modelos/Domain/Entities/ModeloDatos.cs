
namespace Nagaira.Office.Features.Modelos.Domain.Entities;

public sealed record ModeloDatos(
    Guid ProveedorId,
    string Nombre,
    string? Descripcion,
    string Identificador,
    decimal? CostoEntrada,
    decimal? CostoSalida,
    long? VentanaContexto,
    int? MaxTokensSalida,
    decimal? CalidadEstimada,
    DateTimeOffset? FechaUltimaSincronizacion,
    string OrigenDatos,
    string? Moneda = null,
    long? UnidadPrecioTokens = null,
    string? ConfiguracionRuntime = null);
