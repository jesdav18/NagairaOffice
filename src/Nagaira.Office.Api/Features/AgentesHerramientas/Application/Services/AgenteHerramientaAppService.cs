using Nagaira.Office.Features.AgentesHerramientas.Application.Dtos;
using Nagaira.Office.Features.AgentesHerramientas.Application.Interfaces;
using Nagaira.Office.Features.AgentesHerramientas.Application.Services.Interfaces;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Entities;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Repositories;
using Nagaira.Office.Features.AgentesHerramientas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AgentesHerramientas.Application.Services;

public sealed class AgenteHerramientaAppService(
    IAgenteHerramientaDomainService domainService,
    IAgenteHerramientaRepository repository,
    IAgenteHerramientaMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<AgenteHerramienta, AgenteHerramientaClave, AgenteHerramientaDatos, GuardarAgenteHerramientaDto, AgenteHerramientaDto>(
        domainService, repository, mapper, escritura), IAgenteHerramientaAppService
{
}
