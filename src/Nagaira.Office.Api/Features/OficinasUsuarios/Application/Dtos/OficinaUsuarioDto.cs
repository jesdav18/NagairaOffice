
namespace Nagaira.Office.Features.OficinasUsuarios.Application.Dtos;

public sealed record OficinaUsuarioDto(
    Guid OficinaId,
    Guid UsuarioId,
    string Rol,
    bool Activo,
    DateTimeOffset FechaIngreso);
