using System.Text.Json.Serialization;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Domain;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfiguracionRecursosGraficos
{
    public required long MaxBytesCache { get; init; }
    public required int MaxDescargasConcurrentes { get; init; }
    public required int MaxDecodificacionesConcurrentes { get; init; }

    public void Validar()
    {
        ReglasRegistro.Requerir(MaxBytesCache > 0, "El presupuesto de caché gráfica debe ser positivo.");
        ReglasRegistro.Requerir(MaxDescargasConcurrentes > 0, "La concurrencia de descargas debe ser positiva.");
        ReglasRegistro.Requerir(MaxDecodificacionesConcurrentes > 0, "La concurrencia de decodificaciones debe ser positiva.");
    }
}
