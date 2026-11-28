using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Dtos;
using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Interfaces;
using Nagaira.Office.Features.PoliticasEnrutamiento.Application.Services.Interfaces;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Entities;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Repositories;
using Nagaira.Office.Features.PoliticasEnrutamiento.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.PoliticasEnrutamiento.Application.Services;

public sealed class PoliticaEnrutamientoAppService(
    IPoliticaEnrutamientoDomainService domainService,
    IPoliticaEnrutamientoRepository repository,
    IPoliticaEnrutamientoMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<PoliticaEnrutamiento, Guid, PoliticaEnrutamientoDatos, GuardarPoliticaEnrutamientoDto, PoliticaEnrutamientoDto>(
        domainService, repository, mapper, escritura), IPoliticaEnrutamientoAppService
{
}
