using Nagaira.Office.Features.AgentesHerramientas.Application.Dtos;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AgentesHerramientas.Application.Services.Interfaces;

public interface IAgenteHerramientaAppService : IRegistroAppService<AgenteHerramientaClave, GuardarAgenteHerramientaDto, AgenteHerramientaDto>
{
}
