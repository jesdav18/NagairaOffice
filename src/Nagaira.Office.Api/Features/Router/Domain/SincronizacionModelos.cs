using Nagaira.Office.Features.Modelos.Domain.Entities;

namespace Nagaira.Office.Features.Router.Domain;

public static class SincronizacionModelos
{
    public static ModeloDatos Combinar(ConexionProveedor conexion, ModeloDescubierto descubierto, Modelo? modelo, DateTimeOffset fecha)
    {
        return new ModeloDatos(conexion.Credencial.ProveedorId, descubierto.Nombre,
            descubierto.Descripcion ?? modelo?.Descripcion, descubierto.Identificador,
            modelo?.CostoEntrada, modelo?.CostoSalida, descubierto.VentanaContexto ?? modelo?.VentanaContexto,
            descubierto.MaxTokensSalida ?? modelo?.MaxTokensSalida, modelo?.CalidadEstimada,
            fecha, conexion.Codigo, modelo?.Moneda, modelo?.UnidadPrecioTokens, modelo?.ConfiguracionRuntime);
    }
}
