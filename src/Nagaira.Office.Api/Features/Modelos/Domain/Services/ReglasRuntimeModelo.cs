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
