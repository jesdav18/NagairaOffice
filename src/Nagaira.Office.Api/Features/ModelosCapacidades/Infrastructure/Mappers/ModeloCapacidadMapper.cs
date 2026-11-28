using Nagaira.Office.Features.ModelosCapacidades.Application.Dtos;
using Nagaira.Office.Features.ModelosCapacidades.Application.Interfaces;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;

namespace Nagaira.Office.Features.ModelosCapacidades.Infrastructure.Mappers;

public sealed class ModeloCapacidadMapper : IModeloCapacidadMapper
{
    public ModeloCapacidadDatos MapearDatos(GuardarModeloCapacidadDto solicitud)
    {
        return new ModeloCapacidadDatos(
            solicitud.ModeloId,
            solicitud.CapacidadId,
            solicitud.OrigenDato,
            solicitud.FechaVerificacion);
    }

    public ModeloCapacidadDto MapearRespuesta(ModeloCapacidad entidad)
    {
        return new ModeloCapacidadDto(
            entidad.ModeloId,
            entidad.CapacidadId,
            entidad.OrigenDato,
            entidad.FechaVerificacion);
    }
}
