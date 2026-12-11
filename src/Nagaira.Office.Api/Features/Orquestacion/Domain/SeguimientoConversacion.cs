using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;
using Nagaira.Office.Features.Solicitudes.Domain.Entities;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public interface ISeguimientoConversacion
{
    void Validar(Guid operacion, string texto, Conversacion conversacion, Solicitud? solicitud);
}

public sealed class SeguimientoConversacion : ISeguimientoConversacion
{
    public void Validar(Guid operacion, string texto, Conversacion conversacion, Solicitud? solicitud)
    {
        ReglasRegistro.Identificador(operacion, nameof(operacion));
        ReglasRegistro.Texto(texto, nameof(texto));
        ReglasRegistro.Requerir(conversacion.Activo && conversacion.Estado == "ACTIVA"
            && conversacion.PoliticaOrquestacionId.HasValue,
            "La conversacion debe estar activa para recibir mensajes de seguimiento.");
        ReglasRegistro.Requerir(solicitud is not null,
            "El seguimiento requiere una solicitud orquestada.");
        if (solicitud is not null)
        {
            ReglasRegistro.Requerir(solicitud.Id == conversacion.SolicitudId
                && solicitud.OficinaId == conversacion.OficinaId && solicitud.Activo
                && solicitud.AgenteOrquestadorId.HasValue
                && solicitud.Estado is "EN_CURSO" or "EN_REVISION",
                "La solicitud no admite mensajes de seguimiento en su estado actual.");
        }
    }
}
