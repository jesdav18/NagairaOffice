
namespace Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;

public sealed record ModeloCapacidadDatos(
    Guid ModeloId,
    Guid CapacidadId,
    string OrigenDato,
    DateTimeOffset FechaVerificacion);
