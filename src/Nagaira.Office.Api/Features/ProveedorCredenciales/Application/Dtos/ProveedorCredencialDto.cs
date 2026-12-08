
namespace Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;

public sealed record ProveedorCredencialDto(
    Guid Id,
    Guid? ProveedorId,
    Guid OficinaId,
    string Nombre,
    string SecretoReferencia,
    bool Activo,
    DateTimeOffset FechaRegistro,
    DateTimeOffset? FechaModificacion);
