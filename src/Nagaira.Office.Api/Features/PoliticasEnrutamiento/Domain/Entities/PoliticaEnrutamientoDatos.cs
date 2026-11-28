
namespace Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;

public sealed record PoliticaEnrutamientoDatos(
    string Nombre,
    string? Descripcion,
    string Estrategia,
    bool PermitirFallback,
    int IntentosMaximos);
