
namespace Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;

public sealed record GuardarProveedorCredencialDto(
    Guid? ProveedorId,
    Guid OficinaId,
    string Nombre,
    string SecretoReferencia);
