using Nagaira.Office.Features.Permisos.Application.Dtos;
using Nagaira.Office.Features.Permisos.Application.Interfaces;
using Nagaira.Office.Features.Permisos.Application.Services.Interfaces;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Repositories;
using Nagaira.Office.Features.Permisos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Permisos.Application.Services;

public sealed class PermisoAppService(
    IPermisoDomainService domainService,
    IPermisoRepository repository,
    IPermisoMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<Permiso, Guid, PermisoDatos, GuardarPermisoDto, PermisoDto>(
        domainService, repository, mapper, escritura), IPermisoAppService
{
}
