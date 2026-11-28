using Nagaira.Office.Features.Artefactos.Application.Dtos;
using Nagaira.Office.Features.Artefactos.Application.Interfaces;
using Nagaira.Office.Features.Artefactos.Application.Services.Interfaces;
using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Repositories;
using Nagaira.Office.Features.Artefactos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Artefactos.Application.Services;

public sealed class ArtefactoAppService(
    IArtefactoDomainService domainService,
    IArtefactoRepository repository,
    IArtefactoMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Artefacto, Guid, ArtefactoDatos, GuardarArtefactoDto, ArtefactoDto>(
        domainService, repository, mapper, escritura), IArtefactoAppService
{
}
