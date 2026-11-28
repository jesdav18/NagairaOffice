using Nagaira.Office.Features.Capacidades.Domain.Entities;
using Nagaira.Office.Features.Capacidades.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Capacidades.Infrastructure.Persistence;

public sealed class CapacidadRepository(OfficeDbContext context)
    : RegistroRepository<Capacidad, Guid, CapacidadDatos>(context), ICapacidadRepository
{
    protected override Expression<Func<Capacidad, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
