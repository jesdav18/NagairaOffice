
namespace Nagaira.Office.Features.Capacidades.Application.Dtos;

public sealed record CapacidadDto(
    Guid Id,
    string Nombre,
    string Codigo,
    string? Descripcion,
    bool Activo);
