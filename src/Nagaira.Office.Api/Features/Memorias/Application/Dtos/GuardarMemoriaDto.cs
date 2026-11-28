
namespace Nagaira.Office.Features.Memorias.Application.Dtos;

public sealed record GuardarMemoriaDto(
    Guid OficinaId,
    Guid? AgenteId,
    Guid? SolicitudId,
    string Contenido,
    string Tipo);
