using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Shared.Domain;

public sealed class IntegridadGrafoTareas(IIntegridadRepository repository)
{
    public async Task ValidarPadreAsync(Tarea tarea, CancellationToken cancellationToken)
    {
        var grafo = await CargarGrafoAsync(tarea.OficinaId, tarea.SolicitudId, cancellationToken);
        var tareas = grafo.Tareas.Where(registro => registro.Id != tarea.Id).Append(tarea);
        ExigirAciclico(tareas, grafo.Dependencias);
    }

    public async Task ValidarDependenciaAsync(DependenciaTarea dependencia, CancellationToken cancellationToken)
    {
        var grafo = await CargarGrafoAsync(dependencia.OficinaId, dependencia.SolicitudId, cancellationToken);
        var dependencias = grafo.Dependencias
            .Where(registro => registro.Clave != dependencia.Clave)
            .Append(dependencia);
        ExigirAciclico(grafo.Tareas, dependencias);
    }

    private async Task<(IReadOnlyList<Tarea> Tareas, IReadOnlyList<DependenciaTarea> Dependencias)> CargarGrafoAsync(
        Guid oficinaId,
        Guid solicitudId,
        CancellationToken cancellationToken)
    {
        var tareas = await repository.ListarAsync<Tarea>(
            registro => registro.OficinaId == oficinaId && registro.SolicitudId == solicitudId, cancellationToken, incluirInactivos: true);
        var dependencias = await repository.ListarAsync<DependenciaTarea>(
            registro => registro.OficinaId == oficinaId && registro.SolicitudId == solicitudId, cancellationToken);
        return (tareas, dependencias);
    }

    private static void ExigirAciclico(IEnumerable<Tarea> tareas, IEnumerable<DependenciaTarea> dependencias)
    {
        var aristas = tareas.Where(tarea => tarea.TareaPadreId.HasValue)
            .Select(tarea => (Origen: tarea.Id, Destino: tarea.TareaPadreId!.Value))
            .Concat(dependencias.Select(dependencia => (Origen: dependencia.TareaId, Destino: dependencia.TareaPredecesoraId)))
            .Distinct()
            .ToArray();
        var grafo = aristas.GroupBy(arista => arista.Origen)
            .ToDictionary(grupo => grupo.Key, grupo => grupo.Select(arista => arista.Destino).ToArray());

        foreach (var arista in aristas)
        {
            ReglasRegistro.Requerir(!HayCamino(grafo, arista.Destino, arista.Origen),
                "La relación genera un ciclo entre tareas de la solicitud.");
        }
    }

    private static bool HayCamino(IReadOnlyDictionary<Guid, Guid[]> grafo, Guid inicio, Guid destino)
    {
        var pendientes = new Stack<Guid>();
        var visitados = new HashSet<Guid>();
        pendientes.Push(inicio);

        while (pendientes.TryPop(out var actual))
        {
            if (actual == destino)
            {
                return true;
            }

            if (!visitados.Add(actual) || !grafo.TryGetValue(actual, out var vecinos))
            {
                continue;
            }

            foreach (var vecino in vecinos)
            {
                pendientes.Push(vecino);
            }
        }

        return false;
    }
}
