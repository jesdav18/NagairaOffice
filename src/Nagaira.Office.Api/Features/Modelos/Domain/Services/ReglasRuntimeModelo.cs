using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Modelos.Domain.Services;

public interface IReglasRuntimeModelo
{
    void Validar(Modelo modelo);
}

public sealed class ReglasRuntimeModelo : IReglasRuntimeModelo
{
    public void Validar(Modelo modelo)
    {
        var configuracion = ConfiguracionRuntimeModelo.Leer(modelo.ConfiguracionRuntime);
        if (configuracion is null)
        {
            return;
        }

        configuracion.Validar();
        if (configuracion.GeneracionAdaptativa is { } generacion)
        {
            ReglasRegistro.Requerir(modelo.MaxTokensSalida is > 0 && modelo.VentanaContexto is > 0,
                "La generacion adaptativa requiere limites de salida y contexto verificados.");
            ReglasRegistro.Requerir(generacion.TokensSalidaIniciales <= modelo.MaxTokensSalida
                && generacion.IncrementoTokensSalida <= modelo.MaxTokensSalida,
                "Los tokens iniciales y el incremento no pueden superar la capacidad de salida del modelo.");
            ReglasRegistro.Requerir(generacion.TokensSalidaIniciales < modelo.VentanaContexto,
                "La salida inicial debe dejar espacio para la entrada del modelo.");
        }
        if (configuracion.MultiplicadorCacheLectura.HasValue
            || configuracion.MultiplicadorCacheEscritura.HasValue)
        {
            ReglasRegistro.Requerir(modelo.CostoEntrada is >= 0
                && modelo.CostoSalida is >= 0 && modelo.UnidadPrecioTokens is > 0
                && !string.IsNullOrWhiteSpace(modelo.Moneda),
                "Las tarifas de cache requieren precios base, unidad y moneda.");
        }

        ReglasRegistro.Requerir(modelo.VentanaContexto is null
            || configuracion.TokensAdicionalesEntrada < modelo.VentanaContexto,
            "El margen de entrada debe caber en la ventana del modelo.");
    }
}
