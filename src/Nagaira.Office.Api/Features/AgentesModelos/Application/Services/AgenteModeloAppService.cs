using Nagaira.Office.Features.AgentesModelos.Application.Dtos;
using Nagaira.Office.Features.AgentesModelos.Application.Interfaces;
using Nagaira.Office.Features.AgentesModelos.Application.Services.Interfaces;
using Nagaira.Office.Features.AgentesModelos.Domain.Entities;
using Nagaira.Office.Features.AgentesModelos.Domain.Repositories;
using Nagaira.Office.Features.AgentesModelos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AgentesModelos.Application.Services;

public sealed class AgenteModeloAppService(
    IAgenteModeloDomainService domainService,
    IAgenteModeloRepository repository,
    IAgenteModeloMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<AgenteModelo, AgenteModeloClave, AgenteModeloDatos, GuardarAgenteModeloDto, AgenteModeloDto>(
        domainService, repository, mapper, escritura), IAgenteModeloAppService
{
}
