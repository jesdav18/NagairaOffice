using Nagaira.Office.Features.AgentesHerramientas.Application.Dtos;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AgentesHerramientas.Application.Interfaces;

public interface IAgenteHerramientaMapper : IRegistroMapper<AgenteHerramienta, GuardarAgenteHerramientaDto, AgenteHerramientaDatos, AgenteHerramientaDto>
{
}
