using Nagaira.Office.Features.Permisos.Domain.Entities;
using Nagaira.Office.Features.Permisos.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Permisos.Infrastructure.Persistence;

public sealed class PermisoRepository(OfficeDbContext context)
    : RegistroRepository<Permiso, Guid, PermisoDatos>(context), IPermisoRepository
{
    protected override Expression<Func<Permiso, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
