using Nagaira.Office.Features.AgentesModelos.Application.Dtos;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AgentesModelos.Application.Services.Interfaces;

public interface IAgenteModeloAppService : IRegistroAppService<AgenteModeloClave, GuardarAgenteModeloDto, AgenteModeloDto>
{
}
