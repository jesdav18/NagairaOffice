
namespace Nagaira.Office.Features.ModelosCapacidades.Application.Dtos;

public sealed record GuardarModeloCapacidadDto(
    Guid ModeloId,
    Guid CapacidadId,
    string OrigenDato,
    DateTimeOffset FechaVerificacion);
