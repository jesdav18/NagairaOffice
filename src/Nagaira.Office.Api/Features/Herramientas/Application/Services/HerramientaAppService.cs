using Nagaira.Office.Features.Herramientas.Application.Dtos;
using Nagaira.Office.Features.Herramientas.Application.Interfaces;
using Nagaira.Office.Features.Herramientas.Application.Services.Interfaces;
using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Herramientas.Domain.Repositories;
using Nagaira.Office.Features.Herramientas.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Herramientas.Application.Services;

public sealed class HerramientaAppService(
    IHerramientaDomainService domainService,
    IHerramientaRepository repository,
    IHerramientaMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Herramienta, Guid, HerramientaDatos, GuardarHerramientaDto, HerramientaDto>(
        domainService, repository, mapper, escritura), IHerramientaAppService
{
}
