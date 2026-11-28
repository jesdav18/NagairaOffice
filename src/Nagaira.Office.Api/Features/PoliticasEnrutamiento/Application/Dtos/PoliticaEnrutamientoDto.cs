
namespace Nagaira.Office.Features.PoliticasEnrutamiento.Application.Dtos;

public sealed record PoliticaEnrutamientoDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    string Estrategia,
    bool PermitirFallback,
    int IntentosMaximos,
    bool Activo,
    DateTimeOffset FechaCreacion,
    DateTimeOffset? FechaModificacion);
