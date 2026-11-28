using Nagaira.Office.Features.Artefactos.Domain.Entities;
using Nagaira.Office.Features.Artefactos.Domain.Repositories;
using Nagaira.Office.Features.Shared.Infrastructure;
using Nagaira.Office.Infrastructure.Persistence;
using System.Linq.Expressions;

namespace Nagaira.Office.Features.Artefactos.Infrastructure.Persistence;

public sealed class ArtefactoRepository(OfficeDbContext context)
    : RegistroRepository<Artefacto, Guid, ArtefactoDatos>(context), IArtefactoRepository
{
    protected override Expression<Func<Artefacto, bool>> FiltrarClave(Guid clave)
    {
        return entidad => entidad.Id == clave;
    }
}
