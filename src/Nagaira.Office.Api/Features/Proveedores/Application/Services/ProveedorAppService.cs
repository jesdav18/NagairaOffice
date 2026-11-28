using Nagaira.Office.Features.Proveedores.Application.Dtos;
using Nagaira.Office.Features.Proveedores.Application.Interfaces;
using Nagaira.Office.Features.Proveedores.Application.Services.Interfaces;
using Nagaira.Office.Features.Proveedores.Domain.Entities;
using Nagaira.Office.Features.Proveedores.Domain.Repositories;
using Nagaira.Office.Features.Proveedores.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Proveedores.Application.Services;

public sealed class ProveedorAppService(
    IProveedorDomainService domainService,
    IProveedorRepository repository,
    IProveedorMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Proveedor, Guid, ProveedorDatos, GuardarProveedorDto, ProveedorDto>(
        domainService, repository, mapper, escritura), IProveedorAppService
{
}
