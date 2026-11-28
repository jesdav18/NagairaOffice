using Nagaira.Office.Features.AgentesPermisos.Application.Dtos;
using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.AgentesPermisos.Application.Interfaces;

public interface IAgentePermisoMapper : IRegistroMapper<AgentePermiso, GuardarAgentePermisoDto, AgentePermisoDatos, AgentePermisoDto>
{
}
