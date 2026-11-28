
namespace Nagaira.Office.Features.EventosEjecucion.Application.Dtos;

public sealed record GuardarEventoEjecucionDto(
    Guid EjecucionId,
    string Tipo,
    string Detalle);
