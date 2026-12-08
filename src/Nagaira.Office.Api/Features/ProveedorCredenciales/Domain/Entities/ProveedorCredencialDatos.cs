
namespace Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;

public sealed record ProveedorCredencialDatos(
    Guid? ProveedorId,
    Guid OficinaId,
    string Nombre,
    string SecretoReferencia);
