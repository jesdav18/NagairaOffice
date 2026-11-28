using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Agentes.Domain.Services.Interfaces;

public interface IAgenteDomainService : IRegistroDomainService<Agente, Guid, AgenteDatos>
{
}
