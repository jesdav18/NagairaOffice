using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Shared.Domain;

namespace Nagaira.Office.Features.Permisos.Domain.Services.Interfaces;

public interface IPermisoDomainService : IRegistroDomainService<Permiso, Guid, PermisoDatos>
{
}
