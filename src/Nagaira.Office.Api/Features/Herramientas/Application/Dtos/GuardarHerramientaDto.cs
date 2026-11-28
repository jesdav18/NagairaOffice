
namespace Nagaira.Office.Features.Herramientas.Application.Dtos;

public sealed record GuardarHerramientaDto(
    Guid? OficinaId,
    string Nombre,
    string? Descripcion,
    string Codigo,
    string Tipo,
    string Configuracion);
