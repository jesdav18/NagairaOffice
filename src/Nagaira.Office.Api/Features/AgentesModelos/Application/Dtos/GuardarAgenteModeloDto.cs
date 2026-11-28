
namespace Nagaira.Office.Features.AgentesModelos.Application.Dtos;

public sealed record GuardarAgenteModeloDto(
    Guid AgenteId,
    Guid ModeloId,
    bool Predeterminado,
    int Prioridad);
