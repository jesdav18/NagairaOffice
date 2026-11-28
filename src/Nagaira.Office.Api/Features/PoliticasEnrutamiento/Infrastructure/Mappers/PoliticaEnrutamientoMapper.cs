using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Dtos;
using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Interfaces;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Infrastructure.Mappers;

public sealed class PoliticaEnrutamientoMapper : IPoliticaEnrutamientoMapper
{
    public PoliticaEnrutamientoDatos MapearDatos(GuardarPoliticaEnrutamientoDto solicitud)
    {
        return new PoliticaEnrutamientoDatos(
            solicitud.Nombre,
            solicitud.Descripcion,
            solicitud.Estrategia,
            solicitud.PermitirFallback,
            solicitud.IntentosMaximos);
    }

    public PoliticaEnrutamientoDto MapearRespuesta(PoliticaEnrutamiento entidad)
    {
        return new PoliticaEnrutamientoDto(
            entidad.Id,
            entidad.Nombre,
            entidad.Descripcion,
            entidad.Estrategia,
            entidad.PermitirFallback,
            entidad.IntentosMaximos,
            entidad.Activo,
            entidad.FechaCreacion,
            entidad.FechaModificacion);
    }
}
