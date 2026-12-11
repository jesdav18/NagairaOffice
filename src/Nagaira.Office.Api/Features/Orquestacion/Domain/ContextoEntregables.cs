using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public sealed record AlcanceEntregables(Guid[] Tareas, Guid[] Propias, Guid[] Subordinadas, Guid[] Revisiones);

public interface IContextoEntregables
{
    AlcanceEntregables Resolver(Ejecucion ejecucion, IReadOnlyList<Tarea> tareas,
        IReadOnlyList<DependenciaTarea> dependencias, IReadOnlyList<Aprobacion> aprobaciones);
}

public sealed class ContextoEntregables : IContextoEntregables
{
    public AlcanceEntregables Resolver(Ejecucion ejecucion, IReadOnlyList<Tarea> tareas,
        IReadOnlyList<DependenciaTarea> dependencias, IReadOnlyList<Aprobacion> aprobaciones)
    {
        var disponibles = tareas.Where(x => x.OficinaId == ejecucion.OficinaId
            && x.SolicitudId == ejecucion.SolicitudId).ToDictionary(x => x.Id);
        var propias = disponibles.Values.Where(x => x.AgenteId == ejecucion.AgenteId
            && (x.Id == ejecucion.TareaId || ejecucion.Tipo == "MENSAJE"))
            .Select(x => x.Id).ToArray();
        var subordinadas = disponibles.Values.Where(x => ejecucion.Tipo == "COORDINACION"
            || ejecucion.TareaId.HasValue && x.TareaPadreId == ejecucion.TareaId)
            .Select(x => x.Id).ToArray();
        var asignadas = aprobaciones.Where(x => ejecucion.Tipo == "REVISION"
            && x.Id == ReferenciaRevision.Leer(ejecucion.ClaveOperacion)
            && x.SolicitudId == ejecucion.SolicitudId && x.OficinaId == ejecucion.OficinaId
            && x.Estado == "PENDIENTE" && x.AgenteAprobadorId == ejecucion.AgenteId
            && x.ArtefactoId.HasValue).ToArray();
        var alcance = propias.Concat(subordinadas).ToHashSet();
        var pendientes = new Queue<Guid>(alcance.Concat(asignadas.Where(x => x.TareaId.HasValue)
            .Select(x => x.TareaId!.Value)));
        var visitadas = new HashSet<Guid>();
        while (pendientes.TryDequeue(out var tarea))
        {
            if (!disponibles.ContainsKey(tarea) || !visitadas.Add(tarea))
            {
                continue;
            }

            foreach (var dependencia in dependencias.Where(x => x.TareaId == tarea
                && x.SolicitudId == ejecucion.SolicitudId
                && disponibles.ContainsKey(x.TareaPredecesoraId)))
            {
                alcance.Add(dependencia.TareaPredecesoraId);
                pendientes.Enqueue(dependencia.TareaPredecesoraId);
            }
        }

        return new(alcance.ToArray(), propias, subordinadas,
            asignadas.Select(x => x.ArtefactoId!.Value).ToArray());
    }
}
