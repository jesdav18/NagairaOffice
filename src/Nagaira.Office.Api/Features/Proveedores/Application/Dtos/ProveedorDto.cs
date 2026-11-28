
namespace Nagaira.Office.Features.Proveedores.Application.Dtos;

public sealed record ProveedorDto(
    Guid Id,
    string Nombre,
    string Codigo,
    string UrlBase,
    bool Activo,
    DateTimeOffset FechaCreacion,
    DateTimeOffset? FechaModificacion);
