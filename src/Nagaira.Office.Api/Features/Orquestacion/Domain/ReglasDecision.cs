using System.Text.Json;
using Nagaira.Office.Features.Shared.Domain;
namespace Nagaira.Office.Features.Orquestacion.Domain;
public static class ReglasDecision
{
    public static DecisionAgente Leer(string text)
    {
        DecisionAgente? d;
        try{d=JsonSerializer.Deserialize<DecisionAgente>(text,new JsonSerializerOptions(JsonSerializerDefaults.Web){UnmappedMemberHandling=System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow});}
        catch(JsonException){throw new DomainValidationException("Decision JSON invalida; no se aplicaron acciones.");}
        ReglasRegistro.Requerir(d is not null,"Decision vacia.");
        ReglasRegistro.Requerir(d!.Accion is "incorporar" or "delegar" or "corregir" or "comunicar" or "responder" or "entregar" or "solicitar_aprobacion" or "aprobar" or "rechazar" or "esperar" or "bloquear","Accion no soportada.");
        ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(d.Texto)&&d.Texto.Length<=32000,"Explica la accion (maximo 32000 caracteres).");
        if(d.Accion is "incorporar" or "delegar" or "comunicar")ReglasRegistro.Requerir(d.AgenteId.HasValue&&d.AgenteId!=Guid.Empty,"Falta agente destinatario.");
        if(d.Accion=="delegar")ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(d.Criterios)&&d.Criterios.Length<=6000&&(d.Dependencias?.Length??0)<=100,"Faltan criterios o hay demasiadas dependencias.");
        if(d.Accion=="corregir")ReglasRegistro.Requerir(d.TareaId.HasValue&&d.TareaId!=Guid.Empty,"Falta tarea.");
        if(d.Accion is "aprobar" or "rechazar")ReglasRegistro.Requerir(d.AprobacionId.HasValue&&d.AprobacionId!=Guid.Empty,"Falta aprobacion.");
        if(d.Accion=="solicitar_aprobacion")ReglasRegistro.Requerir(!string.IsNullOrWhiteSpace(d.AccionAutorizada)&&d.AccionAutorizada.Length<=200,"Falta accion a autorizar.");
        return d;
    }
}
