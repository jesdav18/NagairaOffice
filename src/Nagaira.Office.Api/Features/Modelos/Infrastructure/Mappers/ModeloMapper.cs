using Nagaira.Office.Features.Modelos.Domain;
using Nagaira.Office.Features.Modelos.Application.Dtos;
using Nagaira.Office.Features.Modelos.Application.Interfaces;
using Nagaira.Office.Features.Modelos.Domain.Entities;

namespace Nagaira.Office.Features.Modelos.Infrastructure.Mappers;

public sealed class ModeloMapper : IModeloMapper
{
    public ModeloDatos MapearDatos(GuardarModeloDto solicitud)
    {
        return new ModeloDatos(
            solicitud.ProveedorId,
            solicitud.Nombre,
            solicitud.Descripcion,
            solicitud.Identificador,
            solicitud.CostoEntrada,
            solicitud.CostoSalida,
            solicitud.VentanaContexto,
            solicitud.MaxTokensSalida,
            solicitud.CalidadEstimada,
            solicitud.FechaUltimaSincronizacion,
            solicitud.OrigenDatos,
            solicitud.Moneda,
            solicitud.UnidadPrecioTokens,
            solicitud.ConfiguracionRuntime?.Serializar());
    }

    public ModeloDto MapearRespuesta(Modelo entidad)
    {
        return new ModeloDto(
            entidad.Id,
            entidad.ProveedorId,
            entidad.Nombre,
            entidad.Descripcion,
            entidad.Identificador,
            entidad.Activo,
            entidad.CostoEntrada,
            entidad.CostoSalida,
            entidad.VentanaContexto,
            entidad.MaxTokensSalida,
            entidad.CalidadEstimada,
            entidad.FechaUltimaSincronizacion,
            entidad.OrigenDatos,
            entidad.Moneda,
            entidad.UnidadPrecioTokens,
            ConfiguracionRuntimeModelo.Leer(entidad.ConfiguracionRuntime));
    }
}
