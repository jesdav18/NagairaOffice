using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using System.Text;
using Nagaira.Office.Features.Orquestacion.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public sealed class PlanificadorDelegacion : IPlanificadorDelegacion
{
    public IReadOnlyList<EncargoPlan> Ordenar(DecisionAgente decision, Guid? tareaPadre,
        IReadOnlyList<Tarea> tareas, IReadOnlyList<DependenciaTarea>? dependencias = null)
    {
        var encargos = decision.Encargos;
        if (encargos is null)
        {
            ReglasRegistro.Requerir(decision.AgenteId.HasValue, "Falta el agente del encargo.");
            encargos = [new EncargoPlan("0", decision.AgenteId!.Value,
                decision.Texto!, decision.Criterios!, decision.Dependencias)];
        }

        ReglasRegistro.Requerir(encargos.Length > 0, "El plan no contiene encargos.");
        ReglasRegistro.Requerir(encargos.All(x => x is not null), "El plan contiene un encargo nulo.");
        var porCodigo = new Dictionary<string, EncargoPlan>(StringComparer.Ordinal);
        foreach (var encargo in encargos)
        {
            ValidarEncargo(encargo, tareaPadre, tareas, dependencias ?? []);
            ReglasRegistro.Requerir(porCodigo.TryAdd(encargo.Codigo, encargo),
                "Los codigos de los encargos deben ser unicos dentro del plan.");
        }

        foreach (var encargo in encargos)
        {
            ReglasRegistro.Requerir((encargo.DependenciasPlan ?? []).All(porCodigo.ContainsKey),
                "El plan contiene una dependencia interna desconocida.");
        }

        var ordenados = new List<EncargoPlan>();
        var resueltos = new HashSet<string>(StringComparer.Ordinal);
        while (ordenados.Count < encargos.Length)
        {
            var habilitados = encargos.Where(x => !resueltos.Contains(x.Codigo)
                && (x.DependenciasPlan ?? []).All(resueltos.Contains)).ToArray();
            ReglasRegistro.Requerir(habilitados.Length > 0, "El plan contiene un ciclo de dependencias.");
            foreach (var encargo in habilitados)
            {
                resueltos.Add(encargo.Codigo);
                ordenados.Add(encargo);
            }
        }

        return ordenados;
    }

    public Tarea? BuscarEquivalente(EncargoPlan encargo, Guid? padre,
        IReadOnlyCollection<Guid> dependencias, EstadoCicloOrquestacion estado)
    {
        var requeridas = dependencias.ToHashSet();
        return estado.Tareas.FirstOrDefault(t => t.TareaPadreId == padre
            && t.AgenteId == encargo.AgenteId
            && Normalizar(t.Descripcion) == Normalizar(encargo.Texto)
            && Normalizar(t.CriteriosAceptacion) == Normalizar(encargo.Criterios)
            && requeridas.SetEquals(estado.Dependencias.Where(x => x.TareaId == t.Id)
                .Select(x => x.TareaPredecesoraId)));
    }

    private string Normalizar(string? texto)
    {
        return string.Join(" ", (texto ?? "").Normalize(NormalizationForm.FormKC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    private void ValidarEncargo(EncargoPlan encargo, Guid? tareaPadre,
        IReadOnlyList<Tarea> tareas, IReadOnlyList<DependenciaTarea> dependencias)
    {
        ReglasRegistro.Texto(encargo.Codigo, nameof(encargo.Codigo));
        ReglasRegistro.Identificador(encargo.AgenteId, nameof(encargo.AgenteId));
        ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(encargo.Texto) && encargo.Texto.Length <= 32000,
            "El encargo requiere una descripcion valida.");
        ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(encargo.Criterios) && encargo.Criterios.Length <= 6000,
            "El encargo requiere criterios verificables.");
        ReglasRegistro.Requerir((encargo.Dependencias ?? []).All(id => tareas.Any(x => x.Id == id)),
            "Las dependencias deben pertenecer a la solicitud.");
        var ancestros = new HashSet<Guid>();
        var actual = tareaPadre;
        while (actual.HasValue)
        {
            ReglasRegistro.Requerir(ancestros.Add(actual.Value), "La jerarquia de tareas contiene un ciclo.");
            actual = tareas.SingleOrDefault(x => x.Id == actual)?.TareaPadreId;
        }

        var pendientes = new Stack<Guid>(encargo.Dependencias ?? []);
        var visitados = new HashSet<Guid>();
        while (pendientes.TryPop(out var predecesora))
        {
            ReglasRegistro.Requerir(!ancestros.Contains(predecesora),
                "El encargo introduce una espera circular con su tarea padre o ancestros.");
            if (!visitados.Add(predecesora))
            {
                continue;
            }

            foreach (var siguiente in dependencias.Where(x => x.TareaId == predecesora)
                .Select(x => x.TareaPredecesoraId)
                .Concat(tareas.Where(x => x.TareaPadreId == predecesora).Select(x => x.Id)))
            {
                pendientes.Push(siguiente);
            }
        }
    }
}
