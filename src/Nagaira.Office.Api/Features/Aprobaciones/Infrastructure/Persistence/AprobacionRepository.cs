using Nagaira.Office.Features.Aprobaciones.Domain.Entities;
using Nagaira.Office.Features.Aprobaciones.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Aprobaciones.Infrastructure.Persistence;

public sealed class AprobacionRepository(OfficeDbContext context)
    : RegistroRepository<Aprobacion, Guid, AprobacionDatos>(context), IAprobacionRepository
{
    protected override Expression<Func<Aprobacion, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
