using Nagaira.Office.Features.Agentes.Application.Dtos;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Agentes.Application.Interfaces;

public interface IAgenteMapper : IRegistroMapper<Agente, GuardarAgenteDto, AgenteDatos, AgenteDto>
{
}
