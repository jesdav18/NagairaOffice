using System.Text.Json.Serialization;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Domain;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfiguracionAnfitrionAmbiental
{
    public required int MaxOficinasActivas { get; init; }
    public required int MaxOficinasConcurrentes { get; init; }
    public required int MaxComandosPendientesTotal { get; init; }
    public required long MaxBytesCuadrosTotal { get; init; }
    public required long IntervaloDepuracionMilisegundos { get; init; }
    public required long TiempoMaximoCierreMilisegundos { get; init; }
    public required int TamanoLoteDepuracion { get; init; }

    public void Validar()
    {
        ReglasRegistro.Requerir(MaxOficinasActivas > 0, "MaxOficinasActivas fuera de rango.");
        ReglasRegistro.Requerir(MaxOficinasConcurrentes > 0, "MaxOficinasConcurrentes fuera de rango.");
        ReglasRegistro.Requerir(MaxComandosPendientesTotal > 0, "MaxComandosPendientesTotal fuera de rango.");
        ReglasRegistro.Requerir(MaxBytesCuadrosTotal > 0, "MaxBytesCuadrosTotal fuera de rango.");
        ReglasRegistro.Requerir(IntervaloDepuracionMilisegundos > 0 && IntervaloDepuracionMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "IntervaloDepuracionMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(TiempoMaximoCierreMilisegundos > 0 && TiempoMaximoCierreMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "TiempoMaximoCierreMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(TiempoMaximoCierreMilisegundos < uint.MaxValue,
            "El cierre supera el rango del temporizador de cancelacion.");
        ReglasRegistro.Requerir(TamanoLoteDepuracion > 0, "TamanoLoteDepuracion fuera de rango.");
        ReglasRegistro.Requerir(MaxOficinasConcurrentes <= MaxOficinasActivas, "La concurrencia supera la capacidad de oficinas activas.");
    }

    public void ValidarCapacidad(ConfiguracionRuntimeAmbiental oficina)
    {
        Validar();
        oficina.Validar();
        ReglasRegistro.Requerir(oficina.MaxComandosPendientes <= MaxComandosPendientesTotal, "La capacidad de comandos de una oficina supera la del anfitrion.");
        ReglasRegistro.Requerir(oficina.MaxBytesCuadros <= MaxBytesCuadrosTotal, "La memoria de una oficina supera la del anfitrion.");
    }
}
