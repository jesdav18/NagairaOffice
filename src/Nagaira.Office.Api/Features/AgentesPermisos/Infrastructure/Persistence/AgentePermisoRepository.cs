using Nagaira.Office.Features.AgentesPermisos.Domain.Entities;
using Nagaira.Office.Features.AgentesPermisos.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.AgentesPermisos.Infrastructure.Persistence;

public sealed class AgentePermisoRepository(OfficeDbContext context)
    : RegistroRepository<AgentePermiso, AgentePermisoClave, AgentePermisoDatos>(context), IAgentePermisoRepository
{
    protected override Expression<Func<AgentePermiso, bool>> FiltrarClave(AgentePermisoClave clave)
    {
        return entidad => entidad.Activo && entidad.AgenteId == clave.AgenteId && entidad.PermisoId == clave.PermisoId && entidad.HerramientaId == null && entidad.RecursoId == null && entidad.EntornoId == null;
    }
}
