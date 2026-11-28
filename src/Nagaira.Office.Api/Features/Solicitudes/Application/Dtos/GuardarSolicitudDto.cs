
namespace Nagaira.Office.Features.Solicitudes.Application.Dtos;

public sealed record GuardarSolicitudDto(
    Guid OficinaId,
    Guid? AgenteOrquestadorId,
    string Titulo,
    string? Descripcion,
    string Estado);
