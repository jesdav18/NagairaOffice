using Nagaira.Office.Features.Conversaciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.InvocacionesHerramientas.Domain;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Orquestacion.Domain;

public interface IRecuperacionOperativa
{
    void ValidarReactivacion(Conversacion conversacion, IReadOnlyList<Ejecucion> ejecuciones,
        IReadOnlyList<InvocacionHerramienta> herramientas, IReadOnlyList<LlamadaModelo> llamadas);
}

public sealed class RecuperacionOperativa : IRecuperacionOperativa
{
    public void ValidarReactivacion(Conversacion conversacion, IReadOnlyList<Ejecucion> ejecuciones,
        IReadOnlyList<InvocacionHerramienta> herramientas, IReadOnlyList<LlamadaModelo> llamadas)
    {
        ReglasRegistro.Requerir(conversacion.Estado == "BLOQUEADA",
            "Solo una conversacion bloqueada admite reactivacion explicita.");
        ReglasRegistro.Requerir(ejecuciones.All(x => x.TokenArrendamiento is null
            && x.Estado is not ("EN_CURSO" or "PAUSA_SOLICITADA" or "INCIERTA")),
            "Existe una intervencion en curso o con resultado incierto; requiere reconciliacion.");
        ReglasRegistro.Requerir(herramientas.All(x => x.Estado is not ("EN_CURSO" or "INCIERTA")),
            "Existen operaciones de herramientas sin confirmar; no se repetiran.");
        ReglasRegistro.Requerir(llamadas.All(x => x.FechaHoraFin.HasValue),
            "Existen llamadas de modelos sin finalizar; no se repetiran.");
    }
}
