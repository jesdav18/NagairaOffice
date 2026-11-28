
namespace Nagaira.Office.Features.Permisos.Application.Dtos;

public sealed record PermisoDto(
    Guid Id,
    string Codigo,
    string Nombre,
    string? Descripcion,
    bool Activo);
