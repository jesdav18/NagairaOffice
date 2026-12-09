using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Domain.Services.Interfaces;

public interface ICicloOrquestacion
{
    bool EstaEnCurso(Ejecucion ejecucion);

    bool HayResultadosPendientes(EstadoCicloOrquestacion estado, Guid ejecucion);

    bool DebeRetomarTarea(EstadoCicloOrquestacion estado, Tarea tarea);

    bool DebeEsperarCoordinacion(EstadoCicloOrquestacion estado, Ejecucion ejecucion);

    EvaluacionIntervencion EvaluarIntervencion(EstadoCicloOrquestacion estado, Ejecucion ejecucion);

    DecisionAgente ValidarDecision(DecisionAgente decision, Ejecucion ejecucion,
        bool coordinador, EstadoCicloOrquestacion estado);

    bool DependenciasAceptadas(Tarea tarea, EstadoCicloOrquestacion estado);

    void ValidarEvidencias(IReadOnlyCollection<Guid> evidencias, Ejecucion ejecucion,
        EstadoCicloOrquestacion estado);

    void ValidarRevision(Aprobacion aprobacion, EstadoCicloOrquestacion estado);

    bool TieneImpedimentoConfirmado(EstadoCicloOrquestacion estado);

    string EstadoTrasSuspension(string conversacion, string ejecucion);
}
