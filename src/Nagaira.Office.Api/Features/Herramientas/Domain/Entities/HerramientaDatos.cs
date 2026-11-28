
namespace Nagaira.Office.Features.Herramientas.Domain.Entities;

public sealed record HerramientaDatos(
    Guid? OficinaId,
    string Nombre,
    string? Descripcion,
    string Codigo,
    string Tipo,
    string Configuracion);
