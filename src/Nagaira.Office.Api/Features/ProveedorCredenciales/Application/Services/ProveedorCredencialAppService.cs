using Nagaira.Office.Features.ProveedorCredenciales.Application.Dtos;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Interfaces;
using Nagaira.Office.Features.ProveedorCredenciales.Application.Services.Interfaces;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Entities;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Repositories;
using Nagaira.Office.Features.ProveedorCredenciales.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.ProveedorCredenciales.Application.Services;

public sealed class ProveedorCredencialAppService(
    IProveedorCredencialDomainService domainService,
    IProveedorCredencialRepository repository,
    IProveedorCredencialMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<ProveedorCredencial, Guid, ProveedorCredencialDatos, GuardarProveedorCredencialDto, ProveedorCredencialDto>(
        domainService, repository, mapper, escritura), IProveedorCredencialAppService
{
}
