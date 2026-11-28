using Nagaira.Office.Features.Agentes.Application.Dtos;
using Nagaira.Office.Features.Agentes.Application.Interfaces;
using Nagaira.Office.Features.Agentes.Domain.Entities;

namespace Nagaira.Office.Features.Agentes.Infrastructure.Mappers;

public sealed class AgenteMapper : IAgenteMapper
{
    public AgenteDatos MapearDatos(GuardarAgenteDto solicitud)
    {
        return new AgenteDatos(
            solicitud.OficinaId,
            solicitud.PoliticaEnrutamientoId,
            solicitud.UsuarioId,
            solicitud.Nombre,
            solicitud.Descripcion,
            solicitud.Tipo,
            solicitud.Instrucciones);
    }

    public AgenteDto MapearRespuesta(Agente entidad)
    {
        return new AgenteDto(
            entidad.Id,
            entidad.OficinaId,
            entidad.PoliticaEnrutamientoId,
            entidad.UsuarioId,
            entidad.Nombre,
            entidad.Descripcion,
            entidad.Tipo,
            entidad.Instrucciones,
            entidad.Activo,
            entidad.FechaCreacion,
            entidad.FechaModificacion);
    }
}
