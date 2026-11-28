
namespace Nagaira.Office.Features.EventosEjecucion.Domain.Entities;

public sealed record EventoEjecucionDatos(
    Guid EjecucionId,
    string Tipo,
    string Detalle);
