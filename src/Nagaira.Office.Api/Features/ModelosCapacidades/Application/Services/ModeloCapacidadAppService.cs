using Nagaira.Office.Features.ModelosCapacidades.Application.Dtos;
using Nagaira.Office.Features.ModelosCapacidades.Application.Interfaces;
using Nagaira.Office.Features.ModelosCapacidades.Application.Services.Interfaces;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Entities;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Repositories;
using Nagaira.Office.Features.ModelosCapacidades.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.ModelosCapacidades.Application.Services;

public sealed class ModeloCapacidadAppService(
    IModeloCapacidadDomainService domainService,
    IModeloCapacidadRepository repository,
    IModeloCapacidadMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<ModeloCapacidad, ModeloCapacidadClave, ModeloCapacidadDatos, GuardarModeloCapacidadDto, ModeloCapacidadDto>(
        domainService, repository, mapper, escritura), IModeloCapacidadAppService
{
}
