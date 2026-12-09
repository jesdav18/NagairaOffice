using System.Text.Json;
using System.Text.Json.Serialization;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public static class ReglasDecision
{
    public static DecisionAgente Leer(string texto)
    {
        DecisionAgente? decision;
        try
        {
            decision = JsonSerializer.Deserialize<DecisionAgente>(texto,
                new JsonSerializerOptions(JsonSerializerDefaults.Web)
                {
                    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
                });
        }
        catch (JsonException)
        {
            throw new DomainValidationException("Decision JSON invalida; no se aplicaron acciones.");
        }

        ReglasRegistro.Requerir(decision is not null, "Decision vacia.");
        ReglasRegistro.Requerir(decision!.Accion is "incorporar" or "delegar" or "corregir"
            or "comunicar" or "responder" or "entregar" or "solicitar_aprobacion"
            or "aprobar" or "rechazar" or "esperar" or "bloquear", "Accion no soportada.");
        ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(decision.Texto)
            && decision.Texto.Length <= 32000, "Explica la accion (maximo 32000 caracteres).");
        if (decision.Accion is "incorporar" or "comunicar"
            || decision.Accion == "delegar" && decision.Encargos is null)
        {
            ReglasRegistro.Requerir(decision.AgenteId.HasValue && decision.AgenteId != Guid.Empty,
                "Falta agente destinatario.");
        }

        if (decision.Accion == "delegar" && decision.Encargos is null)
        {
            ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(decision.Criterios)
                && decision.Criterios.Length <= 6000 && (decision.Dependencias?.Length ?? 0) <= 100,
                "Faltan criterios o hay demasiadas dependencias.");
        }

        ReglasRegistro.Requerir(decision.Encargos is null || decision.Accion == "delegar",
            "Los encargos solo corresponden a una delegacion.");
        if (decision.Accion == "corregir")
        {
            ReglasRegistro.Requerir(decision.TareaId.HasValue && decision.TareaId != Guid.Empty, "Falta tarea.");
        }

        if (decision.Accion is "aprobar" or "rechazar")
        {
            ReglasRegistro.Requerir(decision.AprobacionId.HasValue && decision.AprobacionId != Guid.Empty,
                "Falta aprobacion.");
        }

        if (decision.Accion == "solicitar_aprobacion")
        {
            ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(decision.AccionAutorizada)
                && decision.AccionAutorizada.Length <= 200, "Falta accion a autorizar.");
        }

        return decision;
    }
}
