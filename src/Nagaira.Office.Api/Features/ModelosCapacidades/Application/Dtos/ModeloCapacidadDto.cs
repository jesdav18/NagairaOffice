
namespace Nagaira.Office.Features.ModelosCapacidades.Application.Dtos;

public sealed record ModeloCapacidadDto(
    Guid ModeloId,
    Guid CapacidadId,
    string OrigenDato,
    DateTimeOffset FechaVerificacion);
