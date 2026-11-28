using Nagaira.Office.Features.Capacidades.Application.Dtos;
using Nagaira.Office.Features.Capacidades.Application.Interfaces;
using Nagaira.Office.Features.Capacidades.Domain.Entities;

namespace Nagaira.Office.Features.Capacidades.Infrastructure.Mappers;

public sealed class CapacidadMapper : ICapacidadMapper
{
    public CapacidadDatos MapearDatos(GuardarCapacidadDto solicitud)
    {
        return new CapacidadDatos(
            solicitud.Nombre,
            solicitud.Codigo,
            solicitud.Descripcion);
    }

    public CapacidadDto MapearRespuesta(Capacidad entidad)
    {
        return new CapacidadDto(
            entidad.Id,
            entidad.Nombre,
            entidad.Codigo,
            entidad.Descripcion,
            entidad.Activo);
    }
}
