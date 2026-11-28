
namespace Nagaira.Office.Features.OficinasApariencias.Application.Dtos;

public sealed record GuardarOficinaAparienciaDto(
    Guid OficinaId,
    string Nombre,
    string Configuracion);
