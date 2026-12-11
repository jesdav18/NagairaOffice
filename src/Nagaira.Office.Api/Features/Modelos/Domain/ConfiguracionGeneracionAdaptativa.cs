using System.Text.Json.Serialization;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Modelos.Domain;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfiguracionGeneracionAdaptativa(
    int TokensSalidaIniciales,
    int IncrementoTokensSalida,
    bool RegenerarRespuestaConcisa)
{
    public void Validar()
    {
        ReglasRegistro.Requerir(TokensSalidaIniciales > 0,
            "Los tokens iniciales de generacion deben ser positivos.");
        ReglasRegistro.Requerir(IncrementoTokensSalida > 0,
            "El incremento de salida debe ser positivo.");
    }
}
