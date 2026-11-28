using Nagaira.Office.Features.AgentesPermisos.Application.Dtos;
using Nagaira.Office.Features.AgentesPermisos.Application.Interfaces;
using Nagaira.Office.Features.AgentesPermisos.Application.Services.Interfaces;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Repositories;
using Nagaira.Office.Features.AgentesPermisos.Domain.Services.Interfaces;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AgentesPermisos.Application.Services;

public sealed class AgentePermisoAppService(
    IAgentePermisoDomainService domainService,
    IAgentePermisoRepository repository,
    IAgentePermisoMapper mapper,
    IEscrituraTransaccional escritura)
    : RegistroAppService<AgentePermiso, AgentePermisoClave, AgentePermisoDatos, GuardarAgentePermisoDto, AgentePermisoDto>(
        domainService, repository, mapper, escritura), IAgentePermisoAppService
{
}
