using System.Text.Json.Serialization;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Ambiente.Domain;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ConfiguracionRuntimeAmbiental
{
    public required long IntervaloPlanificadorMilisegundos { get; init; }
    public required long IntervaloPublicacionMilisegundos { get; init; }
    public required long IntervaloSondeoMilisegundos { get; init; }
    public required long IntervaloCheckpointMilisegundos { get; init; }
    public required long MaxAntiguedadCheckpointMilisegundos { get; init; }
    public required long IntervaloEstadoAgentesMilisegundos { get; init; }
    public required long HistorialCuadrosMilisegundos { get; init; }
    public required int MaxCuadrosRetenidos { get; init; }
    public required int MaxComandosPendientes { get; init; }
    public required long MaxBytesCuadros { get; init; }
    public required long ReintentoInicialMilisegundos { get; init; }
    public required long ReintentoMaximoMilisegundos { get; init; }
    public required decimal FactorReintento { get; init; }
    public required long RetencionDetalleComandosSegundos { get; init; }

    public ConfiguracionReproduccionAmbiental? Reproduccion { get; init; }
    public ConfiguracionRecursosGraficos? RecursosGraficos { get; init; }

    public void Validar()
    {
        ReglasRegistro.Requerir(IntervaloPlanificadorMilisegundos > 0 && IntervaloPlanificadorMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "IntervaloPlanificadorMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(IntervaloPublicacionMilisegundos > 0 && IntervaloPublicacionMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "IntervaloPublicacionMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(IntervaloSondeoMilisegundos > 0 && IntervaloSondeoMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "IntervaloSondeoMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(IntervaloCheckpointMilisegundos > 0 && IntervaloCheckpointMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "IntervaloCheckpointMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(MaxAntiguedadCheckpointMilisegundos > 0 && MaxAntiguedadCheckpointMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "MaxAntiguedadCheckpointMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(IntervaloEstadoAgentesMilisegundos > 0 && IntervaloEstadoAgentesMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "IntervaloEstadoAgentesMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(HistorialCuadrosMilisegundos > 0 && HistorialCuadrosMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "HistorialCuadrosMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(MaxCuadrosRetenidos > 0, "MaxCuadrosRetenidos fuera de rango.");
        ReglasRegistro.Requerir(MaxComandosPendientes > 0, "MaxComandosPendientes fuera de rango.");
        ReglasRegistro.Requerir(MaxBytesCuadros > 0, "MaxBytesCuadros fuera de rango.");
        ReglasRegistro.Requerir(ReintentoInicialMilisegundos > 0 && ReintentoInicialMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "ReintentoInicialMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(ReintentoMaximoMilisegundos > 0 && ReintentoMaximoMilisegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerMillisecond, "ReintentoMaximoMilisegundos fuera de rango.");
        ReglasRegistro.Requerir(FactorReintento > 1, "FactorReintento fuera de rango.");
        ReglasRegistro.Requerir(RetencionDetalleComandosSegundos > 0 && RetencionDetalleComandosSegundos <= TimeSpan.MaxValue.Ticks / TimeSpan.TicksPerSecond, "RetencionDetalleComandosSegundos fuera de rango.");
        ReglasRegistro.Requerir(IntervaloPublicacionMilisegundos >= IntervaloPlanificadorMilisegundos, "La publicacion no puede ser mas frecuente que la simulacion.");
        ReglasRegistro.Requerir(IntervaloPlanificadorMilisegundos <= IntervaloCheckpointMilisegundos, "El planificador debe poder cumplir la cadencia de checkpoints.");
        ReglasRegistro.Requerir(IntervaloCheckpointMilisegundos <= MaxAntiguedadCheckpointMilisegundos, "El checkpoint debe persistirse antes de su antiguedad maxima.");
        ReglasRegistro.Requerir(ReintentoInicialMilisegundos <= ReintentoMaximoMilisegundos, "El reintento inicial supera al maximo.");
        ReglasRegistro.Requerir(HistorialCuadrosMilisegundos >= IntervaloSondeoMilisegundos, "El historial debe cubrir al menos un intervalo de sondeo.");
        ReglasRegistro.Requerir(IntervaloSondeoMilisegundos <= int.MaxValue, "El intervalo de sondeo supera el rango del temporizador del navegador.");
        Reproduccion?.Validar(HistorialCuadrosMilisegundos);
        RecursosGraficos?.Validar();
        var cuadrosNecesarios = decimal.Ceiling((decimal)HistorialCuadrosMilisegundos / IntervaloPublicacionMilisegundos) + 1;
        ReglasRegistro.Requerir(MaxCuadrosRetenidos >= cuadrosNecesarios, "La capacidad de cuadros no cubre el historial configurado.");
    }

    public void ValidarCon(ConfiguracionAmbiente ambiente)
    {
        Validar();
        ReglasRegistro.Requerir(double.IsFinite(ambiente.ReservaSegundos) && ambiente.ReservaSegundos > 0
            && ambiente.ReservaSegundos <= TimeSpan.MaxValue.TotalSeconds, "La reserva ambiental no es valida.");
        ReglasRegistro.Requerir(double.IsFinite(ambiente.DesconexionSegundos) && ambiente.DesconexionSegundos > ambiente.ReservaSegundos
            && ambiente.DesconexionSegundos <= TimeSpan.MaxValue.TotalSeconds, "La desconexion ambiental no es valida.");
        ReglasRegistro.Requerir(MaxAntiguedadCheckpointMilisegundos / 1000m < (decimal)ambiente.ReservaSegundos, "La antiguedad del checkpoint debe ser menor que la vigencia de las reservas.");
        ReglasRegistro.Requerir(IntervaloSondeoMilisegundos / 1000m < (decimal)ambiente.DesconexionSegundos, "El sondeo debe renovar la observacion antes de la desconexion.");
    }
}
