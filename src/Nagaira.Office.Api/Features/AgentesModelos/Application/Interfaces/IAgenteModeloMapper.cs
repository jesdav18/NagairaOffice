using Nagaira.Office.Features.AgentesModelos.Application.Dtos;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AgentesModelos.Application.Interfaces;

public interface IAgenteModeloMapper : IRegistroMapper<AgenteModelo, GuardarAgenteModeloDto, AgenteModeloDatos, AgenteModeloDto>
{
}
