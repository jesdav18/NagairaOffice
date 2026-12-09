using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Domain.Services.Interfaces;

public interface IPlanificadorDelegacion
{
    Tarea? BuscarEquivalente(EncargoPlan encargo, Guid? padre,
        IReadOnlyCollection<Guid> dependencias, EstadoCicloOrquestacion estado);

    IReadOnlyList<EncargoPlan> Ordenar(DecisionAgente decision, Guid? tareaPadre,
        IReadOnlyList<Tarea> tareas, IReadOnlyList<DependenciaTarea>? dependencias = null);
}
