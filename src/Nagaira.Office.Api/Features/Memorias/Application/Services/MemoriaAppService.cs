using Nagaira.Office.Features.Memorias.Application.Dtos;
using Nagaira.Office.Features.Memorias.Application.Interfaces;
using Nagaira.Office.Features.Memorias.Application.Services.Interfaces;
using Nagaira.Office.Features.Memorias.Domain.Entities;
using Nagaira.Office.Features.Memorias.Domain.Repositories;
using Nagaira.Office.Features.Memorias.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Memorias.Application.Services;

public sealed class MemoriaAppService(
    IMemoriaDomainService domainService,
    IMemoriaRepository repository,
    IMemoriaMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Memoria, Guid, MemoriaDatos, GuardarMemoriaDto, MemoriaDto>(
        domainService, repository, mapper, escritura), IMemoriaAppService
{
}
