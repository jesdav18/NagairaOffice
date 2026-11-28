
namespace Nagaira.Office.Features.Usuarios.Application.Dtos;

public sealed record UsuarioDto(
    Guid Id,
    string Nombre,
    string Email,
    string IdentidadExterna,
    bool Activo,
    DateTimeOffset FechaCreacion);
