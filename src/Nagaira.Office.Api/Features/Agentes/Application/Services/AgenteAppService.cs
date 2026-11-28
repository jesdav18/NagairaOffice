using Nagaira.Office.Features.Agentes.Application.Dtos;
using Nagaira.Office.Features.Agentes.Application.Interfaces;
using Nagaira.Office.Features.Agentes.Application.Services.Interfaces;
using Nagaira.Office.Features.Agentes.Domain.Entities;
using Nagaira.Office.Features.Agentes.Domain.Repositories;
using Nagaira.Office.Features.Agentes.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Agentes.Application.Services;

public sealed class AgenteAppService(
    IAgenteDomainService domainService,
    IAgenteRepository repository,
    IAgenteMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Agente, Guid, AgenteDatos, GuardarAgenteDto, AgenteDto>(
        domainService, repository, mapper, escritura), IAgenteAppService
{
}
