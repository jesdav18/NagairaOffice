
namespace Nagaira.Office.Features.PoliticasEnrutamiento.Application.Dtos;

public sealed record GuardarPoliticaEnrutamientoDto(
    string Nombre,
    string? Descripcion,
    string Estrategia,
    bool PermitirFallback,
    int IntentosMaximos);
