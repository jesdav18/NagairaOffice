using Nagaira.Office.Features.DependenciasTareas.Domain.Entities;
using Nagaira.Office.Features.DependenciasTareas.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.DependenciasTareas.Infrastructure.Persistence;

public sealed class DependenciaTareaRepository(OfficeDbContext context)
    : RegistroRepository<DependenciaTarea, DependenciaTareaClave, DependenciaTareaDatos>(context), IDependenciaTareaRepository
{
    protected override Expression<Func<DependenciaTarea, bool>> FiltrarClave(DependenciaTareaClave clave)
    {
        return entidad => entidad.TareaId == clave.TareaId && entidad.TareaPredecesoraId == clave.TareaPredecesoraId;
    }
}
