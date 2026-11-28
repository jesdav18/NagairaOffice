using Nagaira.Office.Features.Modelos.Application.Dtos;
using Nagaira.Office.Features.Modelos.Application.Interfaces;
using Nagaira.Office.Features.Modelos.Application.Services.Interfaces;
using Nagaira.Office.Features.Modelos.Domain.Entities;
using Nagaira.Office.Features.Modelos.Domain.Repositories;
using Nagaira.Office.Features.Modelos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Modelos.Application.Services;

public sealed class ModeloAppService(
    IModeloDomainService domainService,
    IModeloRepository repository,
    IModeloMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Modelo, Guid, ModeloDatos, GuardarModeloDto, ModeloDto>(
        domainService, repository, mapper, escritura), IModeloAppService
{
}
