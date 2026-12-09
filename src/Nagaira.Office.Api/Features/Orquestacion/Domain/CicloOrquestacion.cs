using System.Text;
using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Tareas.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public sealed record EstadoCicloOrquestacion(
    IReadOnlyList<Tarea> Tareas,
    IReadOnlyList<Ejecucion> Ejecuciones,
    IReadOnlyList<Aprobacion> Aprobaciones,
    IReadOnlyList<DependenciaTarea> Dependencias);

public static class CicloOrquestacion
{
    public static bool EstaEnCurso(Ejecucion ejecucion)
    {
        return ejecucion.Estado is "PENDIENTE" or "EN_CURSO" or "PAUSA_SOLICITADA"
            or "ESPERANDO_APROBACION";
    }

    public static bool HayResultadosPendientes(EstadoCicloOrquestacion estado, Guid ejecucion)
    {
        return estado.Ejecuciones.Any(x => x.Id != ejecucion && EsTrabajoPendiente(x, estado))
            || estado.Aprobaciones.Any(x => x.Estado == "PENDIENTE"
                && (x.AgenteAprobadorId is null || estado.Ejecuciones.Any(e =>
                    e.Id != ejecucion && e.Tipo == "REVISION" && EstaEnCurso(e)
                    && e.AgenteId == x.AgenteAprobadorId)));
    }

    private static bool EsTrabajoPendiente(Ejecucion ejecucion, EstadoCicloOrquestacion estado)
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

    public static bool DebeEsperarCoordinacion(EstadoCicloOrquestacion estado, Ejecucion ejecucion)
    {
        return ejecucion.Tipo == "COORDINACION"
            && HayResultadosPendientes(estado, ejecucion.Id)
            && !estado.Tareas.Any(x => x.Estado == "REQUIERE_CAMBIOS")
            && ejecucion.ClaveOperacion?.StartsWith("comunicacion:", StringComparison.Ordinal) != true;
    }

    public static DecisionAgente ValidarDecision(DecisionAgente decision, Ejecucion ejecucion,
        bool coordinador, EstadoCicloOrquestacion estado)
    {
        if (coordinador && decision.Accion is "bloquear" or "entregar"
            && HayResultadosPendientes(estado, ejecucion.Id))
        {
            return decision with
            {
                Accion = "esperar",
                Texto = "Hay trabajo o aprobaciones pendientes; la solicitud permanece activa."
            };
        }

        if (decision.Accion == "esperar")
        {
            ReglasRegistro.Requerir(coordinador,
                "La espera del plan corresponde al coordinador. Entrega el resultado, comunica una consulta o solicita la aprobacion necesaria.");
            ReglasRegistro.Requerir(HayResultadosPendientes(estado, ejecucion.Id),
                "No hay resultados pendientes. Evalua los resultados existentes y decide el siguiente paso.");
        }

        if (decision.Accion == "delegar")
        {
            ReglasRegistro.Requerir(coordinador, "Solo el coordinador puede crear tareas.");
            var repetida = BuscarDelegacion(decision, estado);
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
                var tarea = estado.Tareas.SingleOrDefault(x => x.Id == ejecucion.TareaId);
                ReglasRegistro.Requerir(tarea is not null && tarea.AgenteId == ejecucion.AgenteId
                    && tarea.Estado is "PENDIENTE" or "EN_CURSO",
                    "La tarea no admite otro entregable en su estado actual.");
            }
        }

        return decision;
    }

    public static Tarea? BuscarDelegacion(DecisionAgente decision, EstadoCicloOrquestacion estado)
    {
        var dependencias = (decision.Dependencias ?? []).ToHashSet();
        return estado.Tareas.FirstOrDefault(t => t.AgenteId == decision.AgenteId
            && Normalizar(t.Descripcion) == Normalizar(decision.Texto)
            && Normalizar(t.CriteriosAceptacion) == Normalizar(decision.Criterios)
            && dependencias.SetEquals(estado.Dependencias.Where(d => d.TareaId == t.Id)
                .Select(d => d.TareaPredecesoraId)));
    }

    public static bool DependenciasAceptadas(Tarea tarea, EstadoCicloOrquestacion estado)
    {
        return estado.Dependencias.Where(x => x.TareaId == tarea.Id)
            .All(x => estado.Tareas.Any(t => t.Id == x.TareaPredecesoraId && t.Estado == "ACEPTADA"));
    }

    public static void ValidarRevision(Aprobacion aprobacion, EstadoCicloOrquestacion estado)
    {
        ReglasRegistro.Requerir(aprobacion.Estado == "PENDIENTE",
            "La aprobacion ya tiene una decision.");
        if (aprobacion.Accion == "ACEPTAR_TAREA")
        {
            ReglasRegistro.Requerir(aprobacion.ArtefactoId.HasValue
                && estado.Tareas.Any(t => t.Id == aprobacion.TareaId && t.Estado == "EN_REVISION"),
                "La tarea ya no esta esperando la revision de este entregable.");
        }

        if (aprobacion.Accion == "ACEPTAR_SOLICITUD")
        {
            ReglasRegistro.Requerir(aprobacion.ArtefactoId.HasValue
                && estado.Tareas.All(t => t.Estado == "ACEPTADA"),
                "La solicitud no tiene todas sus tareas aceptadas.");
        }
    }

    public static bool TieneImpedimentoConfirmado(EstadoCicloOrquestacion estado)
    {
        return estado.Tareas.Any(x => x.Estado is "BLOQUEADA" or "FALLIDA")
            || estado.Aprobaciones.Any(x => x.Estado == "PENDIENTE"
                && x.AgenteAprobadorId.HasValue
                && !estado.Ejecuciones.Any(e => e.Tipo == "REVISION"
                    && e.AgenteId == x.AgenteAprobadorId && EstaEnCurso(e)));
    }

    public static bool TieneRevisionPendiente(Ejecucion ejecucion, EstadoCicloOrquestacion estado)
    {
        return estado.Aprobaciones.Any(x => x.Estado == "PENDIENTE"
            && x.AgenteAprobadorId == ejecucion.AgenteId
            && (ejecucion.ClaveOperacion?.StartsWith("revisar:", StringComparison.Ordinal) != true
                || ejecucion.ClaveOperacion == "revisar:" + x.Id));
    }

    public static string EstadoTrasSuspension(string conversacion, string ejecucion)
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

    private static string Normalizar(string? texto)
    {
        return string.Join(" ", (texto ?? "").Normalize(NormalizationForm.FormKC)
            .Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }
}
