using Nagaira.Office.Features.Herramientas.Domain.Entities;
using Nagaira.Office.Features.Herramientas.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Herramientas.Infrastructure.Persistence;

public sealed class HerramientaRepository(OfficeDbContext context)
    : RegistroRepository<Herramienta, Guid, HerramientaDatos>(context), IHerramientaRepository
{
    protected override Expression<Func<Herramienta, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
