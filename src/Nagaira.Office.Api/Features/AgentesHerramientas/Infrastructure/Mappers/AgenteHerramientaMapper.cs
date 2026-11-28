using Nagaira.Office.Features.AgentesHerramientas.Application.Dtos;
using Nagaira.Office.Features.AgentesHerramientas.Application.Interfaces;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;

namespace Nagaira.Office.Features.AgentesHerramientas.Infrastructure.Mappers;

public sealed class AgenteHerramientaMapper : IAgenteHerramientaMapper
{
    public AgenteHerramientaDatos MapearDatos(GuardarAgenteHerramientaDto solicitud)
    {
        return new AgenteHerramientaDatos(
            solicitud.OficinaId,
            solicitud.AgenteId,
            solicitud.HerramientaId);
    }

    public AgenteHerramientaDto MapearRespuesta(AgenteHerramienta entidad)
    {
        return new AgenteHerramientaDto(
            entidad.OficinaId,
            entidad.AgenteId,
            entidad.HerramientaId,
            entidad.Activo,
            entidad.FechaRegistro,
            entidad.FechaModificacion);
    }
}
