
namespace Nagaira.Office.Features.OficinasUsuarios.Application.Dtos;

public sealed record GuardarOficinaUsuarioDto(
    Guid OficinaId,
    Guid UsuarioId,
    string Rol);
