using Nagaira.Office.Features.Ejecuciones.Domain.Entities;
using Nagaira.Office.Features.Ejecuciones.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Ejecuciones.Infrastructure.Persistence;

public sealed class EjecucionRepository(OfficeDbContext context)
    : RegistroRepository<Ejecucion, Guid, EjecucionDatos>(context), IEjecucionRepository
{
    protected override Expression<Func<Ejecucion, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
