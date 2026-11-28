
namespace Nagaira.Office.Features.Agentes.Application.Dtos;

public sealed record GuardarAgenteDto(
    Guid OficinaId,
    Guid? PoliticaEnrutamientoId,
    Guid? UsuarioId,
    string Nombre,
    string? Descripcion,
    string Tipo,
    string Instrucciones);
