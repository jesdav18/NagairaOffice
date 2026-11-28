using Nagaira.Office.Features.Permisos.Application.Dtos;
using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Shared.Application;

namespace Nagaira.Office.Features.Permisos.Application.Services.Interfaces;

public interface IPermisoAppService : IRegistroAppService<Guid, GuardarPermisoDto, PermisoDto>
{
}
