using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Orquestacion.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public sealed record EstadoCicloOrquestacion(
    IReadOnlyList<Tarea> Tareas,
    IReadOnlyList<Ejecucion> Ejecuciones,
    IReadOnlyList<Aprobacion> Aprobaciones,
    IReadOnlyList<DependenciaTarea> Dependencias,
    IReadOnlyList<Artefacto> Artefactos,
    IReadOnlyList<ContratoFinalizacion>? Contratos = null);

public sealed class CicloOrquestacion(IPlanificadorDelegacion? planificador = null,
    IContinuidadComunicacion? comunicaciones = null) : ICicloOrquestacion
{
    private readonly IContinuidadComunicacion continuidad = comunicaciones ?? new ContinuidadComunicacion();
    private readonly IPlanificadorDelegacion planes = planificador ?? new PlanificadorDelegacion();

    public bool EstaEnCurso(Ejecucion ejecucion)
    {
        return ejecucion.Estado is "PENDIENTE" or "EN_CURSO" or "PAUSA_SOLICITADA"
            or "ESPERANDO_APROBACION";
    }

    public bool HayResultadosPendientes(EstadoCicloOrquestacion estado, Guid ejecucion)
    {
        return estado.Ejecuciones.Any(x => x.Id != ejecucion && EsTrabajoPendiente(x, estado))
            || estado.Tareas.Any(tarea => tarea.Estado is "PENDIENTE" or "EN_CURSO"
                && DependenciasAceptadas(tarea, estado)
                && !estado.Ejecuciones.Any(x => x.Id == ejecucion && x.TareaId == tarea.Id))
            || estado.Aprobaciones.Any(x => EsAprobacionPendiente(x, estado));
    }

    private bool EsAprobacionPendiente(Aprobacion aprobacion, EstadoCicloOrquestacion estado)
    {
        if (aprobacion.Estado != "PENDIENTE")
        {
            return false;
        }

        if (aprobacion.AgenteAprobadorId is null)
        {
            return true;
        }

        var revisiones = estado.Ejecuciones.Where(x => x.Tipo == "REVISION"
            && x.AgenteId == aprobacion.AgenteAprobadorId
            && ReferenciaRevision.Leer(x.ClaveOperacion) == aprobacion.Id).ToArray();
        return revisiones.Length == 0 || revisiones.Any(EstaEnCurso);
    }

    private bool EsTrabajoPendiente(Ejecucion ejecucion, EstadoCicloOrquestacion estado)
    {
        if (ejecucion.Tipo == "COORDINACION" || !EstaEnCurso(ejecucion))
        {
            return false;
        }

        if (ejecucion.Tipo == "REVISION")
        {
            return TieneRevisionPendiente(ejecucion, estado);
        }

        if (ejecucion.Tipo == "TAREA")
        {
            var tarea = estado.Tareas.SingleOrDefault(x => x.Id == ejecucion.TareaId);
            return tarea is not null && tarea.Estado is "PENDIENTE" or "EN_CURSO"
                && DependenciasAceptadas(tarea, estado);
        }

        return true;
    }

    private bool HaySubtareasPendientes(EstadoCicloOrquestacion estado, Guid? tarea)
    {
        return tarea.HasValue && estado.Tareas.Any(x => x.TareaPadreId == tarea
            && (x.Estado is "PENDIENTE" or "EN_CURSO" && !TieneDependenciaImpedida(x.Id, estado, [])
                || x.Estado == "EN_REVISION" && estado.Aprobaciones.Any(a =>
                    a.TareaId == x.Id && EsAprobacionPendiente(a, estado))));
    }

    private bool TieneDependenciaImpedida(Guid tarea, EstadoCicloOrquestacion estado,
        HashSet<Guid> recorrido)
    {
        if (!recorrido.Add(tarea))
        {
            return true;
        }

        foreach (var dependencia in estado.Dependencias.Where(x => x.TareaId == tarea))
        {
            var predecesora = estado.Tareas.SingleOrDefault(x => x.Id == dependencia.TareaPredecesoraId);
            if (predecesora is null || predecesora.Estado is "BLOQUEADA" or "FALLIDA" or "CANCELADA"
                || TieneDependenciaImpedida(predecesora.Id, estado, recorrido))
            {
                return true;
            }
        }

        recorrido.Remove(tarea);
        return false;
    }

    public bool DebeRetomarTarea(EstadoCicloOrquestacion estado, Tarea tarea)
    {
        var subtareas = estado.Tareas.Where(x => x.TareaPadreId == tarea.Id).ToArray();
        return tarea.Estado is "PENDIENTE" or "EN_CURSO" && subtareas.Length > 0
            && (subtareas.Any(x => x.Estado == "REQUIERE_CAMBIOS")
                || !HaySubtareasPendientes(estado, tarea.Id));
    }

    private bool HayResultadosDeIntervencion(EstadoCicloOrquestacion estado, Ejecucion ejecucion)
    {
        return ejecucion.Tipo == "COORDINACION"
            ? HayResultadosPendientes(estado, ejecucion.Id)
            : HaySubtareasPendientes(estado, ejecucion.TareaId);
    }

    public bool DebeEsperarCoordinacion(EstadoCicloOrquestacion estado, Ejecucion ejecucion)
    {
        var tieneCorrecciones = estado.Tareas.Any(x => x.Estado == "REQUIERE_CAMBIOS"
            && (ejecucion.Tipo == "COORDINACION" && (x.TareaPadreId is null
                    || estado.Tareas.Any(p => p.Id == x.TareaPadreId
                        && p.Estado is "BLOQUEADA" or "FALLIDA" or "CANCELADA"))
                || ejecucion.Tipo == "TAREA" && x.TareaPadreId == ejecucion.TareaId));
        return ejecucion.Tipo is "COORDINACION" or "TAREA"
            && HayResultadosDeIntervencion(estado, ejecucion)
            && !tieneCorrecciones
            && ejecucion.ClaveOperacion?.StartsWith("comunicacion:", StringComparison.Ordinal) != true;
    }

    public EvaluacionIntervencion EvaluarIntervencion(EstadoCicloOrquestacion estado, Ejecucion ejecucion)
    {
        if (!ejecucion.Activo || ejecucion.Estado != "PENDIENTE")
        {
            return new(DisposicionIntervencion.Descartar, "INTERVENCION_NO_PENDIENTE",
                "La intervencion ya no admite adquirir un turno.");
        }

        if (estado.Aprobaciones.Any(x => x.EjecucionId == ejecucion.Id
            && x.InvocacionHerramientaId.HasValue && x.Estado == "PENDIENTE"))
        {
            return new(DisposicionIntervencion.EsperarAprobacion, "APROBACION_PENDIENTE",
                "La operacion conserva su aprobacion pendiente.");
        }

        if (ejecucion.Tipo == "TAREA")
        {
            var tarea = estado.Tareas.SingleOrDefault(x => x.Id == ejecucion.TareaId);
            if (tarea is null || tarea.AgenteId != ejecucion.AgenteId
                || tarea.Estado is not ("PENDIENTE" or "EN_CURSO"))
            {
                return new(DisposicionIntervencion.Descartar, "INTERVENCION_OBSOLETA",
                    "La tarea cambio de estado o de responsable.");
            }

            if (!DependenciasAceptadas(tarea, estado))
            {
                return new(DisposicionIntervencion.EsperarDependencias, "DEPENDENCIAS_PENDIENTES",
                    "La tarea espera la aceptacion de sus dependencias.");
            }

            if (estado.Ejecuciones.Any(x => x.Tipo == "MENSAJE"
                && (EstaEnCurso(x) || x.Estado == "INCIERTA")
                && continuidad.Antecedentes(x, estado.Ejecuciones).Any(origen =>
                    origen.Tipo == "TAREA" && origen.TareaId == tarea.Id
                    && origen.AgenteId == ejecucion.AgenteId)))
            {
                return new(DisposicionIntervencion.EsperarTurno, "COMUNICACION_PENDIENTE",
                    "La tarea conserva una consulta pendiente de respuesta.");
            }

            if (estado.Ejecuciones.Any(x => x.Id != ejecucion.Id && x.TareaId == tarea.Id
                && x.Tipo == "TAREA" && x.Estado is "EN_CURSO" or "PAUSA_SOLICITADA"
                    or "ESPERANDO_APROBACION" or "INCIERTA"))
            {
                return new(DisposicionIntervencion.EsperarTurno, "OPERACION_PREVIA_PENDIENTE",
                    "Otra intervencion conserva la responsabilidad de esta tarea.");
            }
        }

        if (ejecucion.Tipo == "REVISION" && !TieneRevisionPendiente(ejecucion, estado))
        {
            return new(DisposicionIntervencion.Descartar, "REVISION_RESUELTA",
                "La revision ya no tiene una aprobacion pendiente asignada.");
        }

        if (DebeEsperarCoordinacion(estado, ejecucion))
        {
            return new(DisposicionIntervencion.EsperarResultados, "RESULTADOS_PENDIENTES",
                "La coordinacion espera resultados o decisiones de revision.");
        }

        return new(DisposicionIntervencion.Ejecutar, "INTERVENCION_HABILITADA",
            "El estado actual admite procesar la intervencion.");
    }

    public DecisionAgente ValidarDecision(DecisionAgente decision, Ejecucion ejecucion,
        bool coordinador, EstadoCicloOrquestacion estado)
    {
        ReglasRegistro.Requerir(ejecucion.Estado == "EN_CURSO",
            "Solo una intervencion en curso puede proponer decisiones.");
        ValidarResponsable(ejecucion, estado);

        if (decision.Accion is "bloquear" or "entregar"
            && HayResultadosDeIntervencion(estado, ejecucion))
        {
            return decision with
            {
                Accion = "esperar",
                Texto = "Hay trabajo o aprobaciones pendientes; la solicitud permanece activa."
            };
        }

        if (decision.Accion == "esperar")
        {
            ReglasRegistro.Requerir(coordinador || ejecucion.Tipo == "TAREA",
                "Esta intervencion no administra trabajo delegado.");
            ReglasRegistro.Requerir(HayResultadosDeIntervencion(estado, ejecucion),
                "No hay resultados pendientes. Evalua los resultados existentes y decide el siguiente paso.");
        }

        if (decision.Accion == "delegar")
        {
            ValidarDelegacion(decision, ejecucion, coordinador, estado);
            var repetida = decision.Encargos is null
                ? BuscarDelegacion(decision, ejecucion.TareaId, estado)
                : null;
            if (repetida is not null)
            {
                if (HayResultadosPendientes(estado, ejecucion.Id)
                    && repetida.Estado is "PENDIENTE" or "EN_CURSO" or "EN_REVISION")
                {
                    return decision with
                    {
                        Accion = "esperar",
                        TareaId = repetida.Id,
                        Texto = "El encargo ya existe; se conserva la tarea y se espera su resultado."
                    };
                }

                throw new DomainValidationException(
                    $"El encargo ya existe en la tarea {repetida.Id} ({repetida.Estado}). Usa su resultado o el flujo de correccion.");
            }
        }

        if (decision.Accion == "entregar")
        {
            ReglasRegistro.Requerir(coordinador || ejecucion.Tipo == "TAREA",
                "Esta intervencion no puede entregar trabajo.");
            if (coordinador)
            {
                ReglasRegistro.Requerir(estado.Tareas.All(x => x.Estado == "ACEPTADA"),
                    "La entrega final requiere todas las tareas aceptadas.");
            }
            else
            {
                ReglasRegistro.Requerir(estado.Tareas.Where(x => x.TareaPadreId == ejecucion.TareaId)
                    .All(x => x.Estado == "ACEPTADA"),
                    "La tarea requiere todas sus subtareas aceptadas antes de entregar.");
            }
        }

        return decision;
    }

    private void ValidarResponsable(Ejecucion ejecucion, EstadoCicloOrquestacion estado)
    {
        if (ejecucion.Tipo == "TAREA")
        {
            var tarea = estado.Tareas.SingleOrDefault(x => x.Id == ejecucion.TareaId);
            ReglasRegistro.Requerir(tarea is not null && tarea.AgenteId == ejecucion.AgenteId
                && tarea.Estado is "PENDIENTE" or "EN_CURSO",
                "La tarea cambio de responsable o ya no admite decisiones de esta intervencion.");
            ReglasRegistro.Requerir(DependenciasAceptadas(tarea!, estado),
                "La tarea tiene dependencias pendientes de aceptacion.");
        }

        if (ejecucion.Tipo == "REVISION")
        {
            ReglasRegistro.Requerir(TieneRevisionPendiente(ejecucion, estado),
                "La revision ya fue resuelta o pertenece a otro responsable.");
        }
    }

    private void ValidarDelegacion(DecisionAgente decision, Ejecucion ejecucion,
        bool coordinador, EstadoCicloOrquestacion estado)
    {
        ReglasRegistro.Requerir(coordinador || ejecucion.Tipo == "TAREA",
            "Esta intervencion no puede descomponer trabajo.");
        planes.Ordenar(decision, ejecucion.TareaId, estado.Tareas, estado.Dependencias);
    }

    private Tarea? BuscarDelegacion(DecisionAgente decision, Guid? padre, EstadoCicloOrquestacion estado)
    {
        var encargo = new EncargoPlan("0", decision.AgenteId!.Value,
            decision.Texto!, decision.Criterios!, decision.Dependencias);
        return planes.BuscarEquivalente(encargo, padre, decision.Dependencias ?? [], estado);
    }

    public bool DependenciasAceptadas(Tarea tarea, EstadoCicloOrquestacion estado)
    {
        return estado.Dependencias.Where(x => x.TareaId == tarea.Id)
            .All(x => estado.Tareas.Any(t => t.Id == x.TareaPredecesoraId && t.Estado == "ACEPTADA"));
    }

    public void ValidarEvidencias(IReadOnlyCollection<Guid> evidencias, Ejecucion ejecucion,
        EstadoCicloOrquestacion estado)
    {
        foreach (var id in evidencias)
        {
            var artefacto = estado.Artefactos.SingleOrDefault(x => x.Id == id);
            ReglasRegistro.Requerir(artefacto is not null && artefacto.Activo
                && artefacto.OficinaId == ejecucion.OficinaId
                && artefacto.SolicitudId == ejecucion.SolicitudId
                && !string.IsNullOrWhiteSpace(artefacto.HashContenido),
                "La evidencia debe identificar un artefacto confirmado de esta solicitud.");
            var propia = artefacto!.TareaId == ejecucion.TareaId
                && artefacto.EjecucionId.HasValue && estado.Ejecuciones.Any(x =>
                    x.Id == artefacto.EjecucionId && x.AgenteId == ejecucion.AgenteId);
            var aceptada = estado.Aprobaciones.Any(x => x.ArtefactoId == id && x.Estado == "APROBADA");
            ReglasRegistro.Requerir(propia || aceptada,
                "La evidencia compartida requiere un entregable aceptado.");
        }
    }

    public void ValidarRevision(Aprobacion aprobacion, EstadoCicloOrquestacion estado)
    {
        ReglasRegistro.Requerir(aprobacion.Estado == "PENDIENTE",
            "La aprobacion ya tiene una decision.");
        if (aprobacion.Accion is "ACEPTAR_TAREA" or "ACEPTAR_SOLICITUD")
        {
            ValidarArtefactoRevisado(aprobacion, estado);
        }

        if (aprobacion.Accion == "ACEPTAR_TAREA")
        {
            ReglasRegistro.Requerir(estado.Tareas.Any(t => t.Id == aprobacion.TareaId
                && t.Estado == "EN_REVISION"),
                "La tarea ya no esta esperando la revision de este entregable.");
        }

        if (aprobacion.Accion == "ACEPTAR_SOLICITUD")
        {
            ReglasRegistro.Requerir(estado.Tareas.All(t => t.Estado == "ACEPTADA"),
                "La solicitud no tiene todas sus tareas aceptadas.");
            ReglasRegistro.Requerir(!estado.Aprobaciones.Any(x => x.Id != aprobacion.Id
                && x.Estado == "PENDIENTE"),
                "Existen decisiones pendientes antes de aceptar la solicitud.");
        }
    }

    private void ValidarArtefactoRevisado(Aprobacion aprobacion, EstadoCicloOrquestacion estado)
    {
        var artefacto = estado.Artefactos.SingleOrDefault(x => x.Id == aprobacion.ArtefactoId);
        ReglasRegistro.Requerir(artefacto is not null && artefacto.Activo
            && artefacto.OficinaId == aprobacion.OficinaId
            && artefacto.SolicitudId == aprobacion.SolicitudId
            && artefacto.TareaId == aprobacion.TareaId
            && artefacto.EjecucionId == aprobacion.EjecucionId
            && !string.IsNullOrWhiteSpace(artefacto.HashContenido),
            "La revision requiere el entregable persistido de la intervencion original.");
        if (artefacto!.ContratoFinalizacionId.HasValue)
        {
            var contrato = (estado.Contratos ?? []).Where(x => x.SolicitudId == aprobacion.SolicitudId
                && x.TareaId == aprobacion.TareaId).OrderByDescending(x => x.Revision).FirstOrDefault();
            ReglasRegistro.Requerir(contrato is not null && contrato.Id == artefacto.ContratoFinalizacionId
                && aprobacion.ContratoFinalizacionId == contrato.Id,
                "La revision no corresponde al contrato de finalizacion vigente.");
            ReglasRegistro.Requerir(!contrato!.ExigirRevisorDistinto
                || aprobacion.AgenteAprobadorId != aprobacion.AgenteSolicitanteId,
                "El contrato requiere un revisor distinto del productor.");
        }

        ReglasRegistro.Requerir(!estado.Aprobaciones.Any(x => x.Id != aprobacion.Id
            && x.Accion == aprobacion.Accion && x.TareaId == aprobacion.TareaId
            && x.SolicitudId == aprobacion.SolicitudId
            && x.FechaSolicitud > aprobacion.FechaSolicitud),
            "Existe una revision posterior; esta aprobacion no puede aceptar una entrega obsoleta.");
    }

    public bool TieneImpedimentoConfirmado(EstadoCicloOrquestacion estado)
    {
        return estado.Tareas.Any(x => x.Estado is "BLOQUEADA" or "FALLIDA")
            || estado.Aprobaciones.Any(x => x.Estado == "PENDIENTE"
                && x.AgenteAprobadorId.HasValue && !EsAprobacionPendiente(x, estado));
    }

    private bool TieneRevisionPendiente(Ejecucion ejecucion, EstadoCicloOrquestacion estado)
    {
        return estado.Aprobaciones.Any(x => x.Estado == "PENDIENTE"
            && x.AgenteAprobadorId == ejecucion.AgenteId
            && (ejecucion.ClaveOperacion?.StartsWith("revisar:", StringComparison.Ordinal) != true
                || ReferenciaRevision.Leer(ejecucion.ClaveOperacion) == x.Id));
    }

    public string EstadoTrasSuspension(string conversacion, string ejecucion)
    {
        if (ejecucion is "COMPLETADA" or "FALLIDA" or "BLOQUEADA" or "INCIERTA" or "CANCELADA")
        {
            return ejecucion;
        }

        return conversacion switch
        {
            "CANCELADA" => "CANCELADA",
            "ACEPTADA" => "COMPLETADA",
            "BLOQUEADA" => "BLOQUEADA",
            "PAUSADA" => "PAUSADA",
            "ACTIVA" => "PENDIENTE",
            _ => throw new DomainValidationException("Estado de conversacion no reconocido.")
        };
    }

}
