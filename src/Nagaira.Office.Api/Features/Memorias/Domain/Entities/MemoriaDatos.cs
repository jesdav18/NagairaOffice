
namespace Nagaira.Office.Features.Memorias.Domain.Entities;

public sealed record MemoriaDatos(
    Guid OficinaId,
    Guid? AgenteId,
    Guid? SolicitudId,
    string Contenido,
    string Tipo);
