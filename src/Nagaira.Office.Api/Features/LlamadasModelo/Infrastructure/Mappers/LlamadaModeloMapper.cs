using Nagaira.Office.Features.LlamadasModelo.Application.Dtos;
using Nagaira.Office.Features.LlamadasModelo.Application.Interfaces;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;

namespace Nagaira.Office.Features.LlamadasModelo.Infrastructure.Mappers;

public sealed class LlamadaModeloMapper : ILlamadaModeloMapper
{
    public LlamadaModeloDatos MapearDatos(GuardarLlamadaModeloDto solicitud)
    {
        return new LlamadaModeloDatos(
            solicitud.OficinaId,
            solicitud.EjecucionId,
            solicitud.ModeloId,
            solicitud.ProveedorId,
            solicitud.ProveedorCredencialId,
            solicitud.PoliticaEnrutamientoId,
            solicitud.MotivoSeleccion,
            solicitud.NumeroIntento,
            solicitud.Estado,
            solicitud.ErrorCodigo,
            solicitud.TokensEntrada,
            solicitud.TokensSalida,
            solicitud.CostoEntradaAplicado,
            solicitud.CostoSalidaAplicado,
            solicitud.Moneda,
            solicitud.CostoTotal,
            solicitud.FechaHoraFin);
    }

    public LlamadaModeloDto MapearRespuesta(LlamadaModelo entidad)
    {
        return new LlamadaModeloDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.EjecucionId,
            entidad.ModeloId,
            entidad.ProveedorId,
            entidad.ProveedorCredencialId,
            entidad.PoliticaEnrutamientoId,
            entidad.MotivoSeleccion,
            entidad.NumeroIntento,
            entidad.Estado,
            entidad.ErrorCodigo,
            entidad.TokensEntrada,
            entidad.TokensSalida,
            entidad.CostoEntradaAplicado,
            entidad.CostoSalidaAplicado,
            entidad.Moneda,
            entidad.CostoTotal,
            entidad.FechaHoraInicio,
            entidad.FechaHoraFin);
    }
}
