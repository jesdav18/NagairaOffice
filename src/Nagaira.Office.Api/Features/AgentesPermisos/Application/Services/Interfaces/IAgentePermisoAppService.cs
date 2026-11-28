using Nagaira.Office.Features.AgentesPermisos.Application.Dtos;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AgentesPermisos.Application.Services.Interfaces;

public interface IAgentePermisoAppService : IRegistroAppService<AgentePermisoClave, GuardarAgentePermisoDto, AgentePermisoDto>
{
}
