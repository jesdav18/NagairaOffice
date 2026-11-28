
namespace Nagaira.Office.Features.EventosEjecucion.Application.Dtos;

public sealed record EventoEjecucionDto(
    Guid Id,
    Guid EjecucionId,
    string Tipo,
    string Detalle,
    DateTimeOffset FechaEvento);
