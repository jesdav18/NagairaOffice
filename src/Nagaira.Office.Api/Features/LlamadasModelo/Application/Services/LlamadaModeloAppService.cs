using Nagaira.Office.Features.LlamadasModelo.Application.Dtos;
using Nagaira.Office.Features.LlamadasModelo.Application.Interfaces;
using Nagaira.Office.Features.LlamadasModelo.Application.Services.Interfaces;
using Nagaira.Office.Features.LlamadasModelo.Domain.Entities;
using Nagaira.Office.Features.LlamadasModelo.Domain.Repositories;
using Nagaira.Office.Features.LlamadasModelo.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.LlamadasModelo.Application.Services;

public sealed class LlamadaModeloAppService(
    ILlamadaModeloDomainService domainService,
    ILlamadaModeloRepository repository,
    ILlamadaModeloMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<LlamadaModelo, Guid, LlamadaModeloDatos, GuardarLlamadaModeloDto, LlamadaModeloDto>(
        domainService, repository, mapper, escritura), ILlamadaModeloAppService
{
}
