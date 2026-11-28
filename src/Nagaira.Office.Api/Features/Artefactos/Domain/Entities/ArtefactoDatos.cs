
namespace Nagaira.Office.Features.Artefactos.Domain.Entities;

public sealed record ArtefactoDatos(
    Guid OficinaId,
    Guid? SolicitudId,
    Guid? TareaId,
    Guid? EjecucionId,
    string Nombre,
    string Tipo,
    string Ubicacion);
