using System.Text.Json.Serialization;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Domain;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfiguracionReproduccionAmbiental
{
    public required long VentanaEstimacionMilisegundos { get; init; }
    public required decimal ToleranciaJitter { get; init; }
    public required decimal CorreccionMaximaVelocidad { get; init; }
    public required long UmbralCorreccionMilisegundos { get; init; }

    public void Validar(long historialMilisegundos)
    {
        ReglasRegistro.Requerir(VentanaEstimacionMilisegundos > 0 && VentanaEstimacionMilisegundos <= historialMilisegundos,
            "La ventana de estimación debe ser positiva y no superar el historial de cuadros.");
        ReglasRegistro.Requerir(ToleranciaJitter >= 0, "La tolerancia a la variación de recepción no puede ser negativa.");
        ReglasRegistro.Requerir(CorreccionMaximaVelocidad >= 0 && CorreccionMaximaVelocidad < 1,
            "La corrección máxima de velocidad debe ser mayor o igual a cero y menor que uno.");
        ReglasRegistro.Requerir(UmbralCorreccionMilisegundos > 0 && UmbralCorreccionMilisegundos <= historialMilisegundos,
            "El umbral de corrección debe ser positivo y no superar el historial de cuadros.");
    }
}
