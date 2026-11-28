using Nagaira.Office.Features.OficinasApariencias.Domain.Entities;
using Nagaira.Office.Features.OficinasApariencias.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.OficinasApariencias.Infrastructure.Persistence;

public sealed class OficinaAparienciaRepository(OfficeDbContext context)
    : RegistroRepository<OficinaApariencia, Guid, OficinaAparienciaDatos>(context), IOficinaAparienciaRepository
{
    protected override Expression<Func<OficinaApariencia, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
