using Nagaira.Office.Features.Memorias.Domain.Entities;
using Nagaira.Office.Features.Memorias.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Memorias.Infrastructure.Persistence;

public sealed class MemoriaRepository(OfficeDbContext context)
    : RegistroRepository<Memoria, Guid, MemoriaDatos>(context), IMemoriaRepository
{
    protected override Expression<Func<Memoria, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
