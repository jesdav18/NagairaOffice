using Nagaira.Office.Features.AgentesModelos.Application.Dtos;
using Nagaira.Office.Features.AgentesModelos.Application.Interfaces;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;

namespace Nagaira.Office.Features.AgentesModelos.Infrastructure.Mappers;

public sealed class AgenteModeloMapper : IAgenteModeloMapper
{
    public AgenteModeloDatos MapearDatos(GuardarAgenteModeloDto solicitud)
    {
        return new AgenteModeloDatos(
            solicitud.AgenteId,
            solicitud.ModeloId,
            solicitud.Predeterminado,
            solicitud.Prioridad);
    }

    public AgenteModeloDto MapearRespuesta(AgenteModelo entidad)
    {
        return new AgenteModeloDto(
            entidad.AgenteId,
            entidad.ModeloId,
            entidad.Activo,
            entidad.Predeterminado,
            entidad.Prioridad,
            entidad.FechaRegistro,
            entidad.FechaModificacion);
    }
}
