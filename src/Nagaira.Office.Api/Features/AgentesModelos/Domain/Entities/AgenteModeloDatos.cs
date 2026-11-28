
namespace Nagaira.Office.Features.AgentesModelos.Domain.Entities;

public sealed record AgenteModeloDatos(
    Guid AgenteId,
    Guid ModeloId,
    bool Predeterminado,
    int Prioridad);
